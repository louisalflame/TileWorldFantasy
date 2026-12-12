# TileWorldFantasy 專案現況

更新日期：2026-12-12（Asia/Taipei）

## 目前定位與入口

Unity **6000.0.76f1** 的程序化世界生成與參數編輯原型，尚未形成可玩的遊戲循環。
操作入口為 **Editor > WorldMapEditor**，實際生成在
`Assets/Script/Meta/Editor/WorldMapEditor.cs`。
`WorldMap.cs` 仍是未接通的執行期骨架，不能當成完整生成入口。
展示場景 `Assets/Script/Meta/Edtitor/EditScene.unity` 尚保留；Build Settings 沒有正式建置場景。

## 本次改動

使用者允許移除舊模式與相容欄位，並明確允許為完整氣候覆蓋調整高度分布。

- 地形只保留大陸、山區、山稜、細節分層；移除 `USE_LAYERED_TERRAIN`、舊 Perlin 地形、
  局部隆起引用、低地／高山次方與 `SURROUND_DOWN_*` 序列化欄位及對應舊測試。
- 新增 `ClimateCoverage`：以生態表「濕度 → 高度 → 氣溫」為準，保證每一組合都有格子，
  並非僅要求每一軸各自出現所有種類，也不是以不同 Biome enum 的數量代替覆蓋。
- 不重試 seed。按高度排序，保留已足夠的高度帶，將不足高度帶所需的格數從鄰帶移入；
  改變的高度限制在分類邊界，保留高低排序。高度變化不足時可能產生階地。
- 固定外海帶不參與高度調整；可調內部至少需容納完整組合數。現有 4×5×5 表需要 100 格。
  分類權重必須全為正數，過小地圖與零寬分類在生成前報錯，保留原地圖。
- 各高度帶內依原溫度排序，依權重分配至少各有濕度種類數的格子；各溫度組內依原濕度排序，
  以至少一格的配額分配濕度。最後溫度、濕度儲存分類中點，保留原訊號的相對分布。
- 河流重寫為八方向 priority flood 排水網。窪地用最低溢流口連通，平坦區使用已訪問父節點，
  避免循環；不修改原地形，填高面只供水文路由使用。
- 每格陸地供一單位降水，上游水量沿排水網累加，匯流守恆。沒有舊的最高點比例、河長、
  次數與平均值正規化。河流直接使用地形海平面，海上河流圖為零。
- 河寬隨水量平方根增加，隨坡度縮小；平原可繪製多格河道，避免向陡坡擴張。
  `RainParameter` 改為最小集水量、基準河寬、最大河寬、坡度縮減強度，均有中文提示。
  `TileUnit.River` 現在為寬度／最大寬度，0～1；不再代表舊版平均降雨值。
- 存檔 envelope 維持版本 2，內嵌設定 schema 升為 2、生成器標記 `climate-drainage-v2`。
  正式載入流程不遷移舊 schema；既有使用者存檔已依後續要求做一次性轉換（見下）。
  生成與載入仍使用獨立副本，不改寫使用者參數資產。

原始地形的固定世界尺度與跨解析度對應取樣仍保留；完整世界的覆蓋配額、河流與人口依格網，
不保證跨解析度相同。河寬與集水量參數以格數為單位，改解析度時需調整。

## 2026-12-12：既有存檔的一次性遷移

依使用者補充要求，僅轉換當時的主檔與其 `.bak`，沒有加入正式相容程式。
一次性腳本只放在忽略的 `Logs/Unity-climate-project/`，不納入版本控制。

- 原有一份 512×512 地圖與其備份，兩份設定 schema 皆由 1 轉為 2。
- 先輸出副本，逐欄比對全部有效參數、共用引用與 metadata；地圖 Data JSON 保持原字串，未重生地圖。
- 移除地形的舊局部隆起引用與其他已刪欄位，再重新擷取設定引用圖，保留仍使用的巢狀與共用設定。
- 地形與氣候等有效參數保留；舊河流演算法無直接對應換算，改為新版預設值 8／0.6／8／40。
- 原地圖確實由舊生成器生成，因此保留 `layered-world-v1` 來源標記；重新生成後才改為新標記。
- 實際檔案先備份至存檔資料夾的 `MigrationBackup-schema1-20261212-668a66c4/`，再逐檔原子替換；
  替換前後與原始備份皆比對 SHA256。主檔與一般 `.bak` 分別保留各自的參數內容。
- 轉換後於獨立 Unity 副本讀取實際檔案，呼叫 WorldMapEditor 的載入流程成功；未操作原專案介面。
- 再次執行回歸測試：**83 項通過，失敗 0、略過 0**。
  日誌為 `Logs/EditMode-migration-results.xml`、`Logs/EditMode-migration.log`，
  遷移檢查為 `Logs/SavedSettingsMigration-prepare.log`、`Logs/SavedSettingsMigration-verify.log`。

## 2026-12-12：載入後的河流參數操作修正

使用者回報將 `MIN_CATCHMENT` 調至 32 後重新生成沒有明顯效果。查核當時
Project 資產已為 32，但存檔內獨立設定仍為 8。載入後生成使用存檔副本，
因此修改 Project 資產不會影響該次生成，屬於編輯來源不清楚的操作問題。

- Parameter 新增預設展開的「本次生成使用的河流參數」，直接以 SerializedObject 編輯目前
  `_paramRain` 的四個欄位，保留 Undo；說明目前使用資產或存檔／獨立副本。
- 說明修改後按 Create 重新生成，切換 River 預覽不會重新計算；生成完成訊息顯示實際使用的
  `MIN_CATCHMENT`，方便核對。
- 未更改河流演算法，也未改寫使用者當前的參數資產或正常存檔。
- 新增整合回歸：載入值 8 → SerializedProperty 改為 32 → Create 後河流格數減少，
  生成快照採 32、覆寫再載入保持 32，原參數資產與生成前快照保持不變。
- 獨立副本 Unity **6000.0.76f1** 編譯與 EditMode 測試 **84 項全部通過**，失敗 0、略過 0。
  結果與日誌為 `Logs/EditMode-river-controls-results.xml`、`Logs/EditMode-river-controls.log`。
  未實際操作新介面，未驗證完整打包。

## 2026-12-12：源頭剪枝與山坡匯流

使用者希望移除過小源頭支流，並改善圖中規則山坡的平行細河。

- 新增 `MIN_HEADWATER_LENGTH`（預設 8 格，0 關閉）：以最長上游路徑辨識主幹，主幹跨匯流點
  連續計長，側支量到併入更長主幹的位置。短於門檻整段隱藏，整條過短的小河也可移除。
  斜向計實際格網距離；隱藏支流的降水仍參與下游水量與河寬，保留可見主河道連通。
- 新增 `FLOW_CONVERGENCE`（0～1，預設 0.6）：依由上游往下游累積的水量，
  在坡度接近的下坡候選中優先選擇已有水流者。仍受填高排水面與較早 flood rank 約束，無循環。
- 平高候選的處理順序改用固定混合 key，降低原本單純索引排序造成的橫直方向偏差。
  不消耗 Unity 全域亂數，不修改地形。此為格網匯流近似，不能保證完全沒有平行河道。
- 兩欄均加入「本次生成使用的河流參數」、中文提示、參數驗證與設定快照。
  envelope／schema 仍為 2，新生成標記為 `climate-drainage-v3`；既有 schema 2 缺新欄位時
  使用程式預設值，可直接載入，無需再次遷移。載入舊圖後需 Create 才會重算河網。
- 未改寫使用者的參數資產與正常存檔。
- 獨立副本 Unity **6000.0.76f1** 編譯與 EditMode 測試 **94 項全部通過**，失敗 0、略過 0。
  新案例涵蓋兩種矩形山坡的平行河道減少、主幹連通、剪枝不減少降水、整條小河刪除、
  非法設定、SerializedProperty／快照往返與既有 schema 2 的新欄位預設值。
  結果：`Logs/EditMode-headwaters-results.xml`、`Logs/EditMode-headwaters.log`。
- 唯讀使用現有存檔的 512×512 地形、seed 226、MIN_CATCHMENT 20 作圖，
  舊演算法／新匯流未剪枝／新匯流加 8 格剪枝的河流像素分別為 14514／16159／12394。
  匯流本身不保證減少全圖河道面積；剪枝負責刪除短小側支，合流後部分主幹也會變寬。
  已檢查並排圖 `Logs/Headwater-comparison.png`，左舊／中新匯流／右加剪枝，
  原本成排斜向短線明顯減少。日誌為 `Logs/Headwater-review.log`；輸圖腳本僅在忽略的測試副本。
  未實際操作新控制介面，未驗證完整打包。

## 架構導覽

| 路徑 | 用途 |
| --- | --- |
| `Assets/Script/Meta/Editor/WorldMapEditor.cs` | 參數、生成、預覽 |
| `Assets/Script/Meta/Editor/WorldMapEditor.Persistence.cs` | 命名另存、覆寫、列表與載入 |
| `Assets/Script/Meta/Editor/WorldSettingsSnapshot.cs` | 設定引用圖快照與獨立副本 |
| `Assets/Script/Meta/Generator/` | 地形、氣候訊號、覆蓋、魔力、排水河流、人口 |
| `Assets/Script/Meta/GeneratorParameter/` | ScriptableObject 參數與色階 |
| `Assets/Script/Meta/BiomeDistribute/` | 生態表、分類器、自訂 Inspector |
| `Assets/Script/Meta/PopulationDistribute/` | 人口機率與自訂 Inspector |
| `Assets/Script/Meta/GenerationValidation.cs` | 尺寸、數值與參數驗證 |
| `Assets/Script/SaveLoad/` | 地圖驗證、多存檔、原子寫入與備份 |
| `Assets/Tests/Editor/WorldGenerationRegressionTests.cs` | EditMode 回歸測試 |

生成順序：凍結設定 → 地形／濕度／溫度／魔力 → 完整氣候覆蓋（必要時修正高度）
→ 最終地形排水與河流 → 生態與 TileUnit → 人口 → TileDataUnit → 預覽／存檔。
`BlockMonad`、`Executor` 是主執行緒 Coroutine 分段執行，並非背景平行運算。

## 保留的操作與約定

- 生態與人口表改尺寸保留重疊範圍，新格初始化；生態新格需指定資料，縮小會刪除範圍外資料。
- 預覽可縮放、符合視窗、1:1 與手動尺寸；替換／關閉會釋放貼圖。
- 每份地圖同檔保存完整設定與引用圖；同名另存互相獨立，覆寫保留自己的 `.bak`。
- 設定在生成開始凍結；生成後修改參數需重生才會進入新地圖的存檔快照。
- 移動 Unity 資產時保留 `.meta` GUID；執行期不引用 UnityEditor。
- 已移除的 Odin、Ads、Analytics 等插件不因快取殘留而裝回。

## 驗證與重跑

2026-12-12 使用獨立副本與 Unity **6000.0.76f1** 實際編譯並執行
`WorldGenerationRegressionTests`：**83 項通過，失敗 0、略過 0**。
結果與專用日誌為忽略的 `Logs/EditMode-climate-results.xml`、`Logs/EditMode-climate.log`。
測試涵蓋完整組合、缺少高度帶／固定天氣訊號、原有高度保留、排序、完整固定外海帶保護、
不可能設定拒絕、排水無循環與守恆、窪地、坡度縮窄、匯流加寬、矩形 seed 重現與存檔回歸。
最初一輪 78/80：兩個匯流測試 fixture 的地形全在海平面以下，改成保證有陸地的 fixture 後重跑；
另補三項外海帶／舊設定 schema 拒絕案例，最終為上述 83/83。

另於測試副本輸出並檢查 384×256、seed 32 與 9876 的實際生成預覽，
每張由左至右為地形、河流覆蓋、氣候分類：
`Logs/World-climate-river-32.png`、`Logs/World-climate-river-9876.png`。
兩者均有完整 100 種氣候組合，河流格分別為 8479、7866；
此數字是指定資產與解析度的觀察，並非面積保證。專用日誌為 `Logs/Climate-review.log`。
預覽由暫存檢查腳本輸出，未將此腳本加入正式資產。

原專案被開啟時，使用 `Logs/Unity-climate-project/` 的獨立副本測試，不啟動第二個原專案 Editor。
Windows 建議使用 `Unity.com` 取得 console 診斷訊息：

```powershell
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.0.76f1\Editor\Unity.com'
$testProjectPath = (Get-Location).Path # 確認此目錄未被其他 Editor 開啟
& $unityEditor -batchmode -nographics -projectPath $testProjectPath `
  -runTests -testPlatform EditMode -testFilter WorldGenerationRegressionTests `
  -testResults (Join-Path $testProjectPath 'Logs/EditMode-climate-results.xml') `
  -logFile (Join-Path $testProjectPath 'Logs/EditMode-climate.log')
```

編譯、EditMode 測試、實際介面操作與完整打包需分開記錄。檔案測試使用暫存目錄，不改正常存檔。
本次未實際操作 Editor 介面，未驗證完整打包。

## 待辦

- 執行期 `WorldMap.Initialize()` 尚未整合完整流程、`IWorldMap` 仍為空介面。
- `TileUnit.Population` 與 `TileDataUnit.Populations` 尚未統一，前者仍為零。
- Biome 預覽仍用地形色階，尚未改為 `BiomeData.Color`。
- 氣候採分類配額，尚未加入海流、盛行風、雨影或溫度隨高度遞減的物理模型。
- 河流尚無降雨分布權重、湖泊顯示、侵蝕、河床切削與三角洲；窪地流向描述的是填滿後水面排水。
- 大圖的排序、整圖迴圈、預覽與序列化仍可能阻塞主執行緒，需另行量測。
- 正式場景、回合、角色移動、戰鬥、AI 與勝敗流程尚未實作。
