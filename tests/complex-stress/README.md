# Synthetic complex recipe extraction stress suite

Run on Windows with .NET 8, Python 3 (fixture generation only) and a legally installed Unity 2017.4.8f1 Overcooked! 2 installation with BepInEx (for its Mono.Cecil test reference):

    pwsh -File tests/complex-stress/run.ps1 -GameDir "E:\game\steam\steamapps\common\Overcooked! 2"

The distributed mod still requires no Python. This development-only suite uses a deterministic Python standard-library generator to build **newly authored UnityFS v6 / SerializedFile v17 files** with type trees, Texture2D objects, ingredient/composite recipe objects, PPtr links, catalogue metadata and AssetBundle maps. The solid-colour RGBA icons deliberately make reference misbinding visually and programmatically detectable. It does not contain any extracted game assets, and its scene marker files are not playable Unity scenes.

The isolated temporary game root uses a directory junction to the player's official native bundle directory. The parser opens that directory for read access only. Synthetic map resources, generated output, logs and cache writes are temporary and separate from the actual installed game. The script does not install the mod, edit saves, start the game, or delete anything.

The harness compiles the **current production source files** directly; no alternative parser, DTO injection, or simulated success path. It executes ManagedAssetCache.Prepare -> real UnityFS / SerializedFile decoding -> CatalogExtractor -> CardExtractor -> LocalAssets.Validate and exports from those actual decoded card records. Native layout checks use the game's managed RecipeWidgetUIController methods on an uninitialized offline instance, disabling only the engine-dependent static Animator initializer in an in-memory assembly copy. They are not an in-game Unity rendering test.

Coverage:
- 14 nested alternating Mixed/Cooked processing components, 16 ingredient occurrences and 15 actual ordered operations; 48 legitimate single-input components retaining 49 trailing steps.
- 18 child groups with 32 ingredient occurrences and 14 actual ordered nested operations.
- All supported custom recipe type branches (0–5), including legacy Null with cookingStepSO; unsupported type99 cleanly rejected.
- 40 duplicate ingredient occurrences; shared DAG with 256 leaves / 86 process icons. Pathological DAG with 8^6 potential leaf expansions cleanly trips budget rather than running indefinitely.
- Root icon wrapped in a scriptable asset, wrapped ingredient, direct external PPtr, separate map-private file asset-map resolution; exact Texture2D atlas subasset resolution and pixel-by-pixel 10×12 crop validation with two matching Sprite preloads plus an unrelated one.
- Two map-private bundles using the identical bundle filename, serialized name, asset path and PathID, with different actual pixels.
- Same recipe name/different UID; same UID/different name in different maps; duplicate exact identity with broken and recoverable definition.
- Missing root, missing component, cyclic composition and 70-level over-deep component.
- Optional ingredients must not silently become required ingredients.
- Explicit semantic ingredient/operation roles and exact order/group from actual recipe data, including official Horde hamburger meat-only frying. Original native ticket main/mod lanes unchanged, decorated card preserves translated native geometry. Reject malformed operation indices in cache.
- Compact/Comfortable/Large layouts at 60%, 80%, 100%: all extracted icon counts, bounds and non-overlap.
- Native grid for valid bounded cards; controlled fallback for missing/overlarge cards; actual PNG and HTML exports.
- Missing images never remove the catalogue identity or fabricate art.

All outputs, including source hashes, complete log and generated PNG/HTML proofs, stay in the named temporary directory printed at the end. A nonzero program exit indicates one or more failed assertions. Source files with .txt extensions are intentionally copied to an external project to avoid the main Tests.csproj recursive glob. The fixture is **not** a full Unity editor-generated playable map or a reproduction of the exact two user-reported recipes, whose real bundles were not available.
