# Native viewport ownership

The native viewport mounting, surface sizing, frame scheduling and retirement
design is extracted from BethesdaMultitool's BethesdaSceneViewerControl and
BethesdaSceneViewerGraphicsContext12 (Copyright (c) 2026 slfx77, MIT).
The donor snapshot is validation commit 8d868e72d4bc659aa68d318c5224519331d80071.
The original permission notice is retained in LICENSE.MIT.

Shared contains no Bethesda shader, tonemap, water, scene or controller policy.
The adapter supplies graphics leases, actual surfaces and the real native frame.
Separate graphics dependencies and their notices remain with that adapter.
