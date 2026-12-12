# TileWorldFantasy

Procedural world generation and parameter editing prototype, using Unity **6000.0.76f1**.
Read [AGENTS.md](AGENTS.md) and [the project status](docs/PROJECT_STATUS.md) before changing the project.
Open **Editor > WorldMapEditor** to configure, generate, preview and save a world.

## Terrain

Terrain always uses four layers: continents, mountain regions, ridges and details.
The legacy terrain mode, local uplift dependency, power curves and radial falloff fields
have been removed. No compatibility switches or migration code are retained.

Expand **New Map > Parameter > 地形分層與外海設定**. Each layer has an enable switch,
wavelength, octave count, frequency multiplier and amplitude persistence, with Traditional
Chinese tooltips. `LAND_THRESHOLD` controls the continent threshold, not an exact land
percentage. Mountain regions control where ridges and mountain details appear.

`WORLD_SCALE` defines the fixed world domain. Divide wavelengths and coast widths by
this value to get fractions of each map side. Increasing Width / Height samples the same
raw terrain more finely; changing aspect ratio stretches the normalized world. Both
endpoints are sampled, so every edge is ocean. The fixed ocean band blends smoothly
into the interior, with seeded noise extending the coast transition inland.

Raw terrain matches at corresponding coordinates across resolutions. The complete world
also applies climate coverage quotas, then grid-based rivers and population; these stages
do not guarantee identical results across resolutions.

## Guaranteed climate coverage

Every successful world contains **every humidity × height × temperature table cell**,
including combinations assigned to the same biome. All classification weights must be
positive, and every table cell must reference a biome. Resizing the table preserves its
overlapping cells; shrinking removes cells outside the new bounds.

The editable interior must contain at least the number of climate combinations (100 with
the bundled 4 × 5 × 5 table). The fixed ocean band remains unchanged. If its width leaves
insufficient interior, reduce its proportion or increase map resolution. Invalid settings
stop generation with an explanation before replacing the current world.

Coverage preserves terrain elevation order and retains original heights wherever each
height band has enough cells. Otherwise it moves the minimum needed ranked cells into
adjacent height bands, clamping them at the classification boundaries. This can create
terraces when the original terrain has little elevation variation. Climate temperature
and humidity are ranked within each height / temperature group and assigned to weighted
classification bins, each with a guaranteed minimum quota. Existing temperature latitude
and humidity noise determine the order; output values are classification bin centers.
The settings assets are not rewritten by this process.

## Rivers

Rivers use an eight-neighbour drainage network and uniform rainfall of one unit per land
cell. Priority flooding connects depressions through their lowest spillways using a
filled routing surface; it does not carve or overwrite the terrain. Flow stops at the
terrain's `SEA_LEVEL`, with no separate river end-height setting or arbitrary river length.
Tributary discharges add together, with no cycles or repeated source tracing.

Open **New Map > Parameter > 本次生成使用的河流參數** to edit the settings actually
used by the next generation. This section states whether the source is an asset or a
loaded independent copy. After loading a map, editing the Project asset does not change
the loaded copy; edit the inline fields instead. Press **Create** after editing. Switching
to the River preview only displays the existing result. The completion message shows the
minimum catchment used for that generation.

Available controls:

- `MIN_CATCHMENT`: upstream land cells needed to start a visible channel (default 8).
- `MIN_HEADWATER_LENGTH`: minimum source-branch length in cells (default 8; 0 disables).
  Short tributaries are removed up to their junction with a longer stem. The dominant
  stem is measured continuously through junctions to its outlet, so a tiny entire river
  can also disappear. Diagonal steps count as their actual distance. Try 8–16.
- `FLOW_CONVERGENCE`: preference for existing flow among comparable downhill routes
  (0–1, default 0.6). Higher values encourage joining instead of parallel hillside
  channels. At 0, routing uses the steepest downhill option.
- `WIDTH_SCALE`: width at minimum catchment, in cells (default 0.6).
- `MAX_WIDTH`: maximum width in cells (default 8, supported range 1–128).
- `SLOPE_NARROWING`: how strongly steep slopes narrow channels (default 40).

Routing now uses accumulated flow to favour convergence among comparable slopes.
Equal-elevation flood processing uses a deterministic mixed tie order to reduce repeated
row/column bias. It still follows the filled drainage surface without cycles or shortcuts
across higher routing elevations. Parallel channels can still occur where terrain supports
them; this is a grid-based heuristic, not an erosion simulation. Headwater pruning affects
visible channels only: their rainfall still contributes to downstream discharge and width.

Width grows with the square root of discharge and decreases with slope. Mountain streams
are narrow; flatter downstream channels widen as tributaries join. Wider channels paint
multiple land cells without spreading up steep hillsides. `TileUnit.River` stores width /
`MAX_WIDTH` in 0–1, and is zero outside visible channels and in the ocean. River widths and
catchment thresholds are grid-based: tune them when changing resolution. Old rain settings
are removed; existing parameter assets use the new fields' code defaults until edited.

## Preview

In **View Map**, use **縮放（%）** (1–1600%) or enter **顯示寬度 / 顯示高度** and press
Enter. The dimensions remain linked to the map aspect ratio. **符合視窗**, **1:1** and
**清晰格子** control display only. Large previews have scrollbars.

## Saved maps

**New Map > Save** provides named independent saves and overwrite of the current save.
**Load** lists names, dimensions, seeds and times. Both provide **開啟存檔資料夾**.
Each map is one version 2 JSON file under `Application.persistentDataPath/Maps/<ID>.json`,
containing map data and an embedded settings snapshot. Snapshot schema is now **2**, with
generator `climate-drainage-v3`; previous snapshots are rejected rather than migrated.
Schema 2 saves without the new headwater/convergence fields load with code defaults;
no file migration is needed for these added fields. Press Create to apply the new routing
to a loaded world; merely loading preserves its existing river map.
On 2026-12-12, the user's existing main save and its backup were converted once using
an untracked temporary script. Their original metadata, map JSON and active parameter
values were preserved; obsolete fields were removed and rivers received the new defaults.
Original files were archived in a dated MigrationBackup folder beside the saves. This does
not add runtime migration support. The old `world-map.json` and PlayerPrefs formats remain
unsupported.

Generation freezes independent settings copies. Loading restores editable copies without
modifying project assets. Settings edited after generation do not change that world's
snapshot: regenerate to save the edits with the world. Writes validate first, flush a
temporary file, then replace the main file; each save has a `.bak` recovery copy. Failed
loads retain the current world and settings.

## Verification

Run **WorldGenerationRegressionTests** as Unity EditMode tests. See the project status for
the latest observed result and batch command. Tests cover terrain, climate coverage,
drainage conservation and widths, rectangular maps, settings editing and persistence.
File tests use temporary directories and do not overwrite normal saved maps.
