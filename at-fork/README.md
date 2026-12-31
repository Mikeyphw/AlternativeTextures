# Alternative Textures fork — AT-F00 / AT-F01

Baseline: Floogen/AlternativeTextures stable 306ee989e07e1de3346b47faed46b33d65eebd17 (8.1.1); main and upstream-mirror seeded at the same commit. Original license, UniqueID PeacefulEnd.AlternativeTextures, API and content pack layout retained.

## Operator setup

After the initial PR passes AT required CI, establish strict main branch protection with administrator enforcement, force pushes/deletion prohibited. Keep merge commits and auto-merge enabled. Use a repository-scoped AT_SYNC_TOKEN (Contents and Pull requests read/write, Administration read). STARDEW_BUILD_REFERENCES_READ_TOKEN must be read-only for the reference repository; it is accessed only in main-only private qualification. The initial provenance pins the source commit; subsequent sync receipts record tree and merge parents.

## Synchronization

Scheduled every six hours from stable; workflow_dispatch defaults to rehearsal. Set develop=true for read-only development branch rehearsal or publish=true for stable synchronization. Normal non-overlapping Git merges and narrowly safe additive C# imports are supported. Unknown conflict, changed protected path (including workflow and fork-owned helpers), changed source identity, unverified main protection or unexpected ancestry refuses publication. A sync branch/PR never writes main directly. A human must review protected/shared algorithm conflicts; no blanket ours/theirs. Keep the branch head and CI current before merge.

## AT-F01

Discover real-case texture root, metadata and texture paths on case-sensitive and case-insensitive filesystems; index files once per model folder per load (not per seasonal/collective alias), sort split PNGs by numeric suffix as before (with deterministic ties). Ambiguous same-name case collisions raise a clear error and the existing pack-level exception boundary handles them. No files are renamed; reload rebuilds the index. Actual SMAPI content loads receive discovered relative paths.

Portable C# tests exercise mixed-case root/JSON/PNG paths, numeric split ordering, missing files, reload snapshot refresh and case collisions on case-sensitive filesystems. Python policy regressions cover conservative conflict handling. Public Linux/Windows CI builds against pinned public reference assemblies; private main-only build uses checksum-verified pinned game references and uploads no reference artifacts. Device qualification remains required.

## Candidate packaging

After public and trusted private CI pass on the exact main commit, dispatch AT release candidate. It builds against public references, packages only the AT DLL and required source assets/translations/manifest, gives the candidate fork update identity, and records ZIP SHA-256. This does not publish a release automatically. No private game assemblies are bundled.

## AT-F02 indexed model registry

Exact ordinal IDs retain native replacement positions; case-insensitive lookups return the earliest registered matching slot, including case-distinct IDs. Typed name/ID buckets preserve registration order and seasonal-before-unseasonal selection; random draws preserve the native name-based guard, mixed-kind candidate order, and RNG consumption. Replacement updates old bucket memberships in place. Registry lists returned for enumeration are snapshots, so callers cannot break indexes. Existing native token registration order and valid texture update behavior remain; a stale token referring to a replaced model is ignored with a warning rather than indexing slot -1. Registered model IDs/names are assigned during registration; no render-state, texture resource, or animation caching is introduced. Native reload still replaces existing IDs and does not remove absent models (unchanged). Portable tests compare 1,500 deterministic mutation rounds against the upstream linear algorithm and exercise 20,000 registered models. No device FPS or allocation improvements claimed until physical qualification.

## AT-F03 bounded render-time resolution

Shared per-manager direct-mapped 512-slot case-insensitive model memo and 128-slot successful parse memo (last-hit fast paths, bounded key lengths). Every registration clears populated model slots including negative hits and old model references. Mod data is read live, including paint/season/reload changes; compatible guarded paths use one TryGetValue for texture names. Native parse exceptions and culture semantics remain; mutable number formats and oversized inputs use native parsing. Disabled variation decisions read public config lists live with allocation-free iteration. GPU texture retrieval, disposal validation, animation state, dynamic geometry and Content Patcher updates remain live; no per-entity cache or Texture2D memo. EnableOptimizedRenderResolution defaults true; false restores indexed direct resolution, native parsing and native disabled check for A/B testing (single-probe modData reads remain). Regression tests cover cache hits/misses and registration invalidation, bounded collisions, current culture/mutable formats, invalid input and settings mutation. Device performance remains unqualified.
