# TileWorldFantasy

Procedural fantasy map generator with a local web preview and a reusable C# library.
Read [AGENTS.md](AGENTS.md) and [the project status](docs/PROJECT_STATUS.md) before changing the project.

## Web preview · 繪境

On Windows with the .NET 8 SDK, double-click [Start-WorldLab.cmd](Start-WorldLab.cmd).
Alternatively run `dotnet run --project WorldLab/Web -c Release` from this directory and
open [the local map](http://127.0.0.1:5274/). No Unity installation or Node build is needed.
Keep the server running while using the page. Press Ctrl+C in its console to stop it.

Pick a group in the sidebar, adjust its settings and press **重新生成** or roll the dice for
a new seed. Use **河湖** to tune erosion, streams and lakes. Under **日常探索**, select
**水系** for water depth and catchments. Under **生成機制分析**, select **侵蝕** for
incision in metres. Each group remembers its last layer until reload. In **自然地形** and **海拔**,
toggle **侵蝕前地形** to see the original terrain. Pan, zoom and export the current layer as PNG.

Use **氣候** to change the temperature gradient, prevailing wind, moisture supply and
orographic rainfall. Under **日常探索**, hover over **氣溫**, **降雨** or **空氣濕度** maps
to read annual mean temperature, annual precipitation and relative humidity together.
Reverse the wind and regenerate to compare rain shadows. Adjust **蒸發強度** to see
how runoff, lake levels and river discharge respond. In **水系**, purple lakes have no
outflow and teal lakes spill downstream. **水分收支** under **生成機制分析** shows
annual rainfall minus potential evaporation. Terrain incision remains fixed across climates.

Select **土壤濕度** for a 0–100 soil moisture index or **生態分布** for terrestrial
biomes. The **生態** sidebar controls soil retention and nearby river and lake influence.
Click a biome's color swatch to isolate its distribution and click again to restore the map.
Biome percentages exclude oceans and lakes. The web preview has no biome quotas.

**自然地形** uses the generated biomes and soil moisture to color the land, with
shaded relief and softer transitions between habitats. Hover for the local biome and
soil index. **侵蝕前地形** keeps elevation colors because ecology is computed after erosion.

Adjust continental elongation, clustering and baseline land coverage in **大陸**. Tune
shoreline detail, peninsula reach and island density in **海岸**. Compare the same world
using **細化前** and **細化後**.
Both views use the same plate geometry and natural mountain belts. Tune belt width,
continuity and relative age. Use **構造升降** to inspect height changes relative to
stationary plates in the selected view.
Follow the [generation roadmap](https://github.com/louisalflame/TileWorldFantasy/issues/1).
See [WorldLab notes](WorldLab/README.md) for the core API, units and limitations.

## Unity editor · existing workflow

The rest of this README describes the original Unity **6000.0.76f1** workflow.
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
