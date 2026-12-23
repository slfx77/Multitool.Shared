// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Text;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>Compiles shader model 6 permutations with DXC, the <c>dxcompiler.dll</c> of the Microsoft.Direct3D.DXC package.</summary>
/// <remarks>
///     <para>
///         The package's two native libraries are copied beside the tool. The validator <c>dxil.dll</c> is loaded first,
///         by its full path, so that DXC finds it among the loaded modules and signs what it writes: Direct3D 12 refuses an
///         unsigned DXIL container. Each compilation creates its own compiler object, so permutations compile in parallel.
///     </para>
///     <para>
///         The interfaces are called through their virtual tables in the order <c>dxcapi.h</c> of the same package
///         declares them. Only the build-time tool and its compile tests load DXC; an application never does.
///     </para>
///     <para>
///         Includes resolve through the inventory's provider, as FXC's do (<see cref="DxcIncludeHandler" />). One that
///         does not resolve fails with DXC's own message, which names the directive's line.
///     </para>
/// </remarks>
internal static unsafe class DxcCompilation
{
    private const string CompilerLibrary = "dxcompiler.dll";
    private const string ValidatorLibrary = "dxil.dll";
    private const uint CodePageUtf8 = 65001;
    private const int OutputObject = 1;
    private const int OutputErrors = 2;

    private static readonly Guid CompilerClass = new(0x73e22d93, 0xe6ce, 0x47f3, 0xb5, 0xbf, 0xf0, 0x66, 0x4f, 0x39, 0xc1, 0xb0);
    private static readonly Guid Compiler3Interface = new("228B4687-5A6A-4730-900C-9702B2203F54");
    private static readonly Guid ResultInterface = new("58346CDA-DDE7-4497-9461-6F87AF5E0659");
    private static readonly Guid BlobInterface = new("8BA5FB08-5195-40e2-AC58-0D989C3A0102");
    private static readonly Guid BlobUtf8Interface = new("3DA636C9-BA71-4024-A301-30CBF125305B");
    private static readonly Guid VersionInfo2Interface = new("fb6904c4-42f0-4b62-9c46-983af7da7c83");
    private static readonly Guid UtilsClass = new("6245d6af-66e0-48fd-80b4-4d271796748c");
    private static readonly Guid UtilsInterface = new("4605C4CB-2019-492A-ADA4-65F20BB7D67F");
    private static readonly StrategyBasedComWrappers ComWrappers = new();

    // The address of DxcCreateInstance; a function pointer type cannot be a type argument.
    private static readonly Lazy<IntPtr> CreateInstance =
        new(LoadLibraries, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Compiles one root text to signed DXIL.</summary>
    /// <param name="source">The root text under its canonical name, prepended definitions included.</param>
    /// <param name="entryPoint">The exact entry point.</param>
    /// <param name="profile">The target, for example <c>vs_6_0</c>.</param>
    /// <param name="includes">The borrowed provider that resolves the root's includes.</param>
    /// <param name="definitions">Macros passed in this order.</param>
    /// <param name="options">The permutation's compile options.</param>
    /// <param name="cancellationToken">Observed before and after the native compiler runs.</param>
    /// <returns>The DXIL container, independent of any native memory.</returns>
    /// <exception cref="InvalidOperationException">The compiler fails; DXC's diagnostics are included.</exception>
    internal static byte[] Compile(ShaderSource source, string entryPoint, string profile,
        IShaderSourceProvider includes, IReadOnlyList<ShaderMacro> definitions, ShaderCompileOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryPoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile);
        ArgumentNullException.ThrowIfNull(includes);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var arguments = BuildArguments(source.Name, entryPoint, profile, definitions, options);
        var text = Encoding.UTF8.GetBytes(source.Text);
        var argumentPointers = new IntPtr[arguments.Count];
        var handler = new DxcIncludeHandler(includes, source);
        void* includeHandler = null;
        void* compiler = null;
        void* result = null;
        try
        {
            for (var index = 0; index < arguments.Count; index++)
            {
                argumentPointers[index] = Marshal.StringToHGlobalUni(arguments[index]);
            }

            includeHandler = ToNative(handler);
            compiler = Create(CompilerClass, Compiler3Interface);
            fixed (byte* textPointer = text)
            fixed (IntPtr* argumentArray = argumentPointers)
            {
                var buffer = new DxcBuffer { Pointer = textPointer, Size = (nuint)text.Length, Encoding = CodePageUtf8 };
                var resultInterface = ResultInterface;
                // IDxcCompiler3::Compile, slot 3: source, arguments, count, include handler, riid, result.
                var compile = (delegate* unmanaged[Stdcall]<void*, DxcBuffer*, IntPtr*, uint, void*, Guid*, void**, int>)
                    VirtualMethod(compiler, 3);
                Check(compile(compiler, &buffer, argumentArray, (uint)argumentPointers.Length, includeHandler,
                    &resultInterface, &result), "IDxcCompiler3::Compile");
            }

            int status;
            // IDxcOperationResult::GetStatus, slot 3.
            var getStatus = (delegate* unmanaged[Stdcall]<void*, int*, int>)VirtualMethod(result, 3);
            Check(getStatus(result, &status), "IDxcResult::GetStatus");
            var diagnostics = ReadErrors(result);
            if (status < 0 || handler.Failure is not null)
            {
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"DXC failed to compile '{source.Name}' ({entryPoint}, {profile}), 0x{status:X8}: {diagnostics}"),
                    handler.Failure);
            }

            var bytecode = ReadObject(result);
            cancellationToken.ThrowIfCancellationRequested();
            return bytecode;
        }
        finally
        {
            Release(result);
            Release(compiler);
            Release(includeHandler);
            foreach (var pointer in argumentPointers)
            {
                if (pointer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(pointer);
                }
            }
        }
    }

    /// <summary>The fixed arguments DXC receives for a permutation, after the source name.</summary>
    /// <param name="sourceName">The canonical root name; DXC names it in diagnostics.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="profile">The target.</param>
    /// <param name="definitions">Macros in caller order.</param>
    /// <param name="options">The compile options.</param>
    /// <returns>The complete argument list.</returns>
    internal static List<string> BuildArguments(string sourceName, string entryPoint, string profile,
        IReadOnlyList<ShaderMacro> definitions, ShaderCompileOptions options)
    {
        var arguments = new List<string> { sourceName, "-E", entryPoint, "-T", profile };
        arguments.AddRange(options.ToDxcArguments());
        foreach (var definition in definitions)
        {
            arguments.Add("-D");
            arguments.Add(string.IsNullOrEmpty(definition.Definition)
                ? definition.Name
                : definition.Name + "=" + definition.Definition);
        }

        return arguments;
    }

    /// <summary>Reads the identity of the DXC this process compiles with.</summary>
    /// <returns>The compiler's file version, the version and commit it reports, and the validator's file version.</returns>
    /// <exception cref="InvalidOperationException">The library does not report its version.</exception>
    internal static ShaderCompilerIdentity ReadIdentity()
    {
        void* compiler = Create(CompilerClass, Compiler3Interface);
        void* version = null;
        try
        {
            var versionInterface = VersionInfo2Interface;
            // IUnknown::QueryInterface, slot 0.
            var query = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)VirtualMethod(compiler, 0);
            Check(query(compiler, &versionInterface, &version), "QueryInterface(IDxcVersionInfo2)");
            uint major;
            uint minor;
            // IDxcVersionInfo::GetVersion, slot 3; IDxcVersionInfo2::GetCommitInfo, slot 5.
            var getVersion = (delegate* unmanaged[Stdcall]<void*, uint*, uint*, int>)VirtualMethod(version, 3);
            Check(getVersion(version, &major, &minor), "IDxcVersionInfo::GetVersion");
            uint commits;
            byte* hash = null;
            var getCommit = (delegate* unmanaged[Stdcall]<void*, uint*, byte**, int>)VirtualMethod(version, 5);
            Check(getCommit(version, &commits, &hash), "IDxcVersionInfo2::GetCommitInfo");
            string commitHash;
            try
            {
                commitHash = Marshal.PtrToStringUTF8((IntPtr)hash) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeCoTaskMem((IntPtr)hash);
            }

            var folder = AppContext.BaseDirectory;
            var compilerFile = FileVersion(Path.Combine(folder, CompilerLibrary));
            var validatorFile = FileVersion(Path.Combine(folder, ValidatorLibrary));
            return new ShaderCompilerIdentity(ShaderCompilerFamily.Dxc, string.Create(CultureInfo.InvariantCulture,
                $"{CompilerLibrary} {compilerFile} ({major}.{minor}, commit {commits} {commitHash}); {ValidatorLibrary} {validatorFile}"));
        }
        finally
        {
            Release(version);
            Release(compiler);
        }
    }

    /// <summary>Copies a text into a new blob DXC reads as UTF-8.</summary>
    /// <param name="text">The text.</param>
    /// <returns>An <c>IDxcBlobEncoding</c> with one reference, which the receiver releases.</returns>
    internal static IntPtr CreateTextBlob(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        void* utils = Create(UtilsClass, UtilsInterface);
        try
        {
            void* blob = null;
            // IDxcUtils::CreateBlob, slot 6: data, size, code page, blob. An empty text still needs an address.
            byte empty = 0;
            fixed (byte* data = bytes)
            {
                var create = (delegate* unmanaged[Stdcall]<void*, void*, uint, uint, void**, int>)
                    VirtualMethod(utils, 6);
                Check(create(utils, data is null ? &empty : data, (uint)bytes.Length, CodePageUtf8, &blob),
                    "IDxcUtils::CreateBlob");
            }

            return (IntPtr)blob;
        }
        finally
        {
            Release(utils);
        }
    }

    /// <summary>Exposes an include handler to DXC.</summary>
    /// <param name="handler">The handler; the returned reference keeps it alive.</param>
    /// <returns>Its <c>IDxcIncludeHandler</c> interface, which the caller releases.</returns>
    private static void* ToNative(DxcIncludeHandler handler)
    {
        var unknown = (void*)ComWrappers.GetOrCreateComInterfaceForObject(handler, CreateComInterfaceFlags.None);
        try
        {
            var handlerInterface = typeof(IDxcIncludeHandler).GUID;
            void* native = null;
            // IUnknown::QueryInterface, slot 0.
            var query = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)VirtualMethod(unknown, 0);
            Check(query(unknown, &handlerInterface, &native), "QueryInterface(IDxcIncludeHandler)");
            return native;
        }
        finally
        {
            Release(unknown);
        }
    }

    private static string FileVersion(string path)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        return string.Create(CultureInfo.InvariantCulture,
            $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}");
    }

    private static IntPtr LoadLibraries()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The shader pack tool runs DXC on Windows.");
        }

        var folder = AppContext.BaseDirectory;
        NativeLibrary.Load(Path.Combine(folder, ValidatorLibrary));
        var compiler = NativeLibrary.Load(Path.Combine(folder, CompilerLibrary));
        return NativeLibrary.GetExport(compiler, "DxcCreateInstance");
    }

    private static void* Create(Guid classId, Guid interfaceId)
    {
        void* instance = null;
        var create = (delegate* unmanaged[Stdcall]<Guid*, Guid*, void**, int>)CreateInstance.Value;
        Check(create(&classId, &interfaceId, &instance), "DxcCreateInstance");
        return instance;
    }

    private static string ReadErrors(void* result)
    {
        void* errors = null;
        try
        {
            var utf8 = BlobUtf8Interface;
            // IDxcResult::GetOutput, slot 7: kind, riid, object, optional name.
            var getOutput = (delegate* unmanaged[Stdcall]<void*, int, Guid*, void**, void**, int>)VirtualMethod(result, 7);
            if (getOutput(result, OutputErrors, &utf8, &errors, null) < 0 || errors is null)
            {
                return string.Empty;
            }

            // IDxcBlobUtf8::GetStringPointer, slot 6; GetStringLength, slot 7.
            var pointer = ((delegate* unmanaged[Stdcall]<void*, byte*>)VirtualMethod(errors, 6))(errors);
            var length = ((delegate* unmanaged[Stdcall]<void*, nuint>)VirtualMethod(errors, 7))(errors);
            return pointer is null ? string.Empty : Encoding.UTF8.GetString(pointer, checked((int)length)).Trim();
        }
        finally
        {
            Release(errors);
        }
    }

    private static byte[] ReadObject(void* result)
    {
        void* blob = null;
        try
        {
            var blobInterface = BlobInterface;
            var getOutput = (delegate* unmanaged[Stdcall]<void*, int, Guid*, void**, void**, int>)VirtualMethod(result, 7);
            Check(getOutput(result, OutputObject, &blobInterface, &blob, null), "IDxcResult::GetOutput(DXC_OUT_OBJECT)");
            if (blob is null)
            {
                throw new InvalidOperationException("DXC reported success without an object.");
            }

            // IDxcBlob::GetBufferPointer, slot 3; GetBufferSize, slot 4.
            var pointer = ((delegate* unmanaged[Stdcall]<void*, byte*>)VirtualMethod(blob, 3))(blob);
            var size = ((delegate* unmanaged[Stdcall]<void*, nuint>)VirtualMethod(blob, 4))(blob);
            if (pointer is null || size == 0)
            {
                throw new InvalidOperationException("DXC reported success with an empty object.");
            }

            return new ReadOnlySpan<byte>(pointer, checked((int)size)).ToArray();
        }
        finally
        {
            Release(blob);
        }
    }

    private static void* VirtualMethod(void* instance, int slot)
    {
        return (*(void***)instance)[slot];
    }

    private static void Release(void* instance)
    {
        if (instance is not null)
        {
            // IUnknown::Release, slot 2.
            ((delegate* unmanaged[Stdcall]<void*, uint>)VirtualMethod(instance, 2))(instance);
        }
    }

    private static void Check(int hresult, string call)
    {
        if (hresult < 0)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"{call} failed with 0x{hresult:X8}."));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DxcBuffer
    {
        public void* Pointer;
        public nuint Size;
        public uint Encoding;
    }
}
