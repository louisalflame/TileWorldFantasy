# TileWorldFantasy

Procedural fantasy map generator with a local web preview and a reusable C# library.
Read [AGENTS.md](AGENTS.md) and [the project status](docs/PROJECT_STATUS.md) before changing the project.

## Web preview · 繪境

On Windows with the .NET 8 SDK, double-click [Start-WorldLab.cmd](Start-WorldLab.cmd).
Alternatively run `dotnet run --project WorldLab/Web -c Release` from this directory and
open [the local map](http://127.0.0.1:5274/). No Unity installation or Node build is needed.
Keep the server running while using the page. Press Ctrl+C in its console to stop it.

Start in **生成設定 → 世界** to choose a seed, preset and map size. Adjust any group and
press **重新生成** to apply all settings. A gold dot marks groups with pending edits.
Switch to **地圖資料** for statistics and filters on the displayed map. Switching panels
preserves pending edits. Use **生成設定 → 河湖** to tune erosion, streams and lakes. Under **日常探索**, select
**水系** for water depth and catchments. Under **生成機制分析**, select **侵蝕** for
incision in metres. Each group remembers its last layer until reload. Rivers and lakes
are shown automatically on terrain maps. Pan, zoom and export the current layer as PNG.

Open **地圖資料 → 大陸與島嶼** or click land in **自然地形** to highlight a
landmass and see its area, highest point and three most common biomes.
The list separates **大陸**, **島群** and **零散島嶼**. A continent covers at
least 5% of the whole map. An island group needs a dense patch of at least
five islands large enough to count at the world scale. Tiny islets can join
a nearby group. Isolated pairs and triples stay separate. Click a group to highlight all
its islands or expand its arrow to select one. Each island links back to
its group. Click **定位最高點** to zoom in, or click the ocean to clear the
selection. Inland lakes connect their shores but contribute no land area.

Open **地圖資料 → 地形** or **日常探索 → 地形分區** to explore plains, hills,
mountains, plateaus and basins. Select a type to highlight it worldwide or click
one contiguous region to see its area, mean elevation, climate and top three
biomes. The analysis excludes oceans and lakes and leaves the generated map unchanged.

Use **生成設定 → 地底資源** to choose among ten basic resources, adjust density
and deposit scale, and change the frequency of gold, silver and gems.
Raise **資源集中度** (default 40%) to cluster deposits of the same kind without
changing target counts. Open **日常探索 → 地底資源** or **地圖資料 → 資源**
to filter by land or seabed, kind and depth. Seabed deposits include shelf oil
and less common iron, copper, gold, silver and sulfur on oceanic crust.
Click a deposit to see its size, richness, depth and mapped area. Select a
kind and expand **逐處查看** to locate individual deposits.

Use **生成設定 → 魔力** to tune ambient strength, ley line density, spring density
and spread. Set strength to 0% to turn magic off. Open **地圖資料 → 魔力** or
**日常探索 → 魔力分布** to highlight one of five concentration levels or inspect
any location. Gold lines and stars follow active plate boundaries. Cyan ones
can appear independently anywhere on land or at sea. [Untyped magic](WorldLab/README.md#無屬性魔力)
leaves terrain, habitats and deposits unchanged.

Open **地圖資料 → 海洋** from any layer to see ocean and lake depths and seabed statistics.
Select **海拔與水深** for a shaded map with separate land elevation and water
depth scales. Lakes use depth below their own surface. Click a seabed feature
in **海洋** to highlight it on this map.

Select **生成機制分析 → 沉積** to see alluvial plains in gold, delta land in orange,
sea outlets as circles and lake inlets as squares. Hover for deposit thickness.
Change **生成設定 → 河湖 → 泥沙供應比例** and regenerate to see how deposition changes the
shoreline and drainage. The default sediment supply is 60%.

Select **流域** under **日常探索** to see basins with visible rivers. Other land
appears in gray. Click a colored area to isolate a basin or a channel in **水系** or **流域** to highlight its
upstream catchment and downstream route. The route keeps the original widths of
tributaries and main channels. **地圖資料 → 河湖** shows the stream order, river length,
source elevation, flow and outlet type. Click the background or **顯示全部** to clear.

Use **生成設定 → 世界** to edit the seed, generate
with a random seed, reset all fields or select **標準**, **群島**, **乾燥** or **冰封**.
Switching presets keeps the seed and replaces all other generation settings.
Press **重新生成** to apply. The summary above the button shows the edited preset and seed.
**生成設定 → 海洋** controls sea level and the open ocean border.

Open **世界設定檔** to download the displayed world's settings as JSON or load a file
and regenerate the map. Regenerate before saving to include pending edits.
Only [current-version settings files](WorldLab/README.md#世界設定檔) are supported.
An incompatible file leaves the displayed map and pending edits intact.

Use **氣候** to change the temperature gradient, prevailing wind, moisture supply and
orographic rainfall. Under **生成機制分析**, hover over **氣溫**, **降雨** or **空氣濕度** maps
to read annual mean temperature, annual precipitation and relative humidity together.
Adjust **盛行風占比** from 40% to 100% in steps of five percentage points.
Half the remaining share goes to seasonal reversals and a quarter to each
crosswind. The default is 60% prevailing, 20% reverse and 10% from each side.
The shares update immediately. Press **重新生成** to apply the change.
Rainfall is calibrated over land and ocean together. Local rainfall, runoff
and lake area can change as rain shifts across a mountain range.
Near-surface humidity increases on low coasts facing any direction. This reduces
plant water loss. Regional humidity still drives the river and lake water budget.
Reverse the wind and regenerate to compare rain shadows. Adjust **蒸發強度** to see
how runoff, lake levels and river discharge respond. In **水系**, purple lakes have no
outflow and teal lakes spill downstream. **水分收支** under **生成機制分析** shows
annual rainfall minus potential evaporation. Terrain incision remains fixed across climates.

Select **生成機制分析 → 土壤濕度** for the 0–100 soil moisture index or
**日常探索 → 生態分布** for habitats.
Under **生成設定 → 生態**, adjust soil retention, nearby water influence and
the distribution of 24 land biomes. **河湖補水強度** controls both the strength
and reach of moisture along riverbanks and lakeshores. Larger lakes and rivers
support wider green belts on flat ground. Lower **森林形成傾向** to 65% for more
moist meadows without increasing lake area. Increase **植被分布尺度** for
larger patches of grassland and forest.
In **地圖資料 → 生態 → 陸地生態**, click a biome's color swatch to isolate its distribution and click again to restore the map.
All five groups and their individual land biomes use total land area for percentages. The web preview has no biome quotas.

Choose **地圖資料 → 生態 → 水域生態** for 22 [river, lake, coastal and marine habitats](WorldLab/README.md#水域生態).
Rapids and lowland rivers use channel length, excluding the final segment
entering the sea. **海岸與河口** compares rocky shores, sandy and gravel beaches, mudflats, mangroves and estuaries
by area. These belts extend inland according to relief, flow and sediment,
preserving the underlying land biome. Highlighting keeps their extent unchanged.
Mangroves grow inland through warm, moist lowland forests along gentle shores.
Lakes, shallow seas and deep seas each use their own surface area.
Shallow habitats include reefs, seagrass and kelp forests. Below 200 m,
the map distinguishes plains, slopes, seamounts, submarine canyons and trenches.

Use **山系** to adjust volcano density and scale. Both default to 100%.
Select **生成機制分析 → 火山活動** to inspect cones, shields, calderas, volcanic
islands, submarine volcanoes and deep-sea vent fields. Volcanoes shape the
terrain before climate and drainage. Flank vents form secondary peaks, and older
mountains have deeper radial valleys and more gaps in their crater rims.
Volcanic barrens follow the irregular rim and downhill paths on active slopes.
Some enclosed active craters hold lava lakes or, in large calderas, lava seas.
Select **岩漿湖** or **岩漿海** under **地圖資料 → 火山**, then use the locate button
to visit each pool. They do not contribute to freshwater or lake statistics.
See [volcanic terrain](WorldLab/README.md#火山地形與熱泉) for the classification rules.

**自然地形** uses the generated biomes and soil moisture to color the land, with
shaded relief and softer transitions between habitats. Hover for the local biome and
soil index.

The **大陸** panel groups eight sliders under **大陸輪廓** for continent
shape and coverage and **海岸與群島** for shoreline detail, peninsula reach and
island density. Use **山系** to tune belt width,
continuity and relative age. Use **構造升降** to inspect height changes relative to
stationary plates.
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
