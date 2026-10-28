# glTF matrix admission compatibility

`ModelGltfMatrixAdmission.cs` adapts the decomposition, matrix/quaternion conversion
and norm arithmetic of **vector_math 2.1.4** for the representation checks of
Khronos glTF-Validator 2.0.0-dev.3.10. The C# adaptation retains the original
float32 storage boundaries, trace/diagonal selection and reflected-scale
convention. It is marked BSD-3-Clause rather than being relicensed as owned 0BSD
code. No Dart runtime or additional package dependency is introduced.

Sources:

- [vector_math 2.1.4 Matrix4](https://github.com/google/vector_math.dart/blob/v2.1.4/lib/src/vector_math/matrix4.dart)
- [vector_math 2.1.4 Quaternion](https://github.com/google/vector_math.dart/blob/v2.1.4/lib/src/vector_math/quaternion.dart)
- [Upstream license](https://github.com/google/vector_math.dart/blob/v2.1.4/LICENSE)
- [Validator behavioral rule](https://github.com/KhronosGroup/glTF-Validator/blob/bcd52cc4/lib/src/utils.dart)

The validator is a behavioral reference for the strict 5e-5 admission threshold;
its implementation is not bundled. Shared adds finite-affine and SharpGLTF
admission, keeps authored matrices unchanged, and uses its existing independently
measured affine lowering when direct matrix emission is inadmissible.

The following upstream BSD notice applies to the adapted Matrix4 and Quaternion
math. Media's existing notice rule includes this file in build, publish and
package materials, preserving the binary distribution notice.

Copyright 2015, Google Inc. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:
   * Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above
copyright notice, this list of conditions and the following disclaimer
in the documentation and/or other materials provided with the
distribution.
   * Neither the name of Google Inc. nor the names of its
contributors may be used to endorse or promote products derived from
this software without specific prior written permission.
THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
