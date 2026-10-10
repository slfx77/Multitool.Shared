# Native buffer UV oracle

October 10, 2026. Source `82d15f687ba1b61726b31af529749f59c2594c8e`.

One loop bound now covers every per-map UV lane through the current 152-byte SceneGpuVertex stride. The old bound left five Vector2 lanes at offsets112–144 zero. All other expected bytes and assertions remain unchanged.

Full Gallery build: 948 warnings, zero errors, 385.42s; 50 frozen inputs unchanged. 0 scoped findings map to identical baseline statements; zero introduced. The [machine receipt](scene-buffer-uv-oracle-20261010.json) records exact source/dependency/payload hashes and verified gzip logs.

Actual native replay remains unrun. Historical peer 26-check evidence is not qualification of this payload. Only the UV claim is released; the seven script cancellation claims and broader acceptance work remain active. No consumer pin, renderer, shader or processing change; no GPU/GUI run or payload copies.
