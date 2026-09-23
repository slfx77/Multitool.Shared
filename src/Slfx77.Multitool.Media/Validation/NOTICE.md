# Khronos glTF Validator integration notice

The files in this directory are Multitool's own work under the repository root
[0BSD license](../../../LICENSE). They locate, identify and run an external
validator executable and parse its JSON reports; they contain no validator code.

BethesdaMultitool's `GltfValidatorRunner` and NeversoftMultitool's validator
helpers were behavior references only. No code was copied from either.

The embedded `gltf-validator.json` resource is Multitool's pin of the Khronos
glTF Validator release (version, commit, archive and member sizes and SHA-256
digests measured by Multitool). It is data about the validator, not part of it.

The validator payload itself (Khronos glTF-Validator, Copyright The Khronos
Group Inc., Apache-2.0, with embedded Dart runtime, BoringSSL and zlib
components) is not part of this library, of any package, or of any distribution.
Its upstream `NOTICES` file omits the BoringSSL and zlib notices, so it must not
be redistributed until a separate notice review is recorded. Each user restores
it into their own cache directory with
`tools/vendor/gltf-validator/gltf_validator_tool.py`; see
`tools/vendor/gltf-validator/README.md` for provenance and restore instructions.
