namespace SharpGLTF.Schema2;

partial class Node
{
    public MeshGpuInstancing GetGpuInstancing()
    {
        return GetExtension<MeshGpuInstancing>();
    }

    public MeshGpuInstancing UseGpuInstancing()
    {
        var ext = GetGpuInstancing();
        if (ext == null)
        {
            ext = new MeshGpuInstancing(this);
            SetExtension(ext);
        }

        return ext;
    }

    public void RemoveGpuInstancing()
    {
        RemoveExtensions<MeshGpuInstancing>();
    }
}
