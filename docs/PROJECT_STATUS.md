# TileWorldFantasy 專案現況

更新日期：2026-12-27（Asia/Taipei）

另見 [靜態世界生成研究筆記](research/planet-simulation/README.md)（2026-12-26），對照地形、氣溫濕度、生態與河流的設計。實作進度以本頁和程式為準。

## 目前定位與入口

目前先做能調參、生成與探索的奇幻地圖工具，供故事發想及未來 Unity 遊戲使用。世界採平面連續公里座標，邊緣保留水域，格網用於取樣與排水。手繪編輯、魔力改變環境、特殊山河命名均留待後續。

### 2026-12-27　自然地形顯示生態

- [自然地形著色](../WorldLab/Web/wwwroot/natural.js) 使用現有生態與土壤濕度，柔化陸地交界並保留坡面陰影、岩壁、海岸及河湖。指向陸地可查看生態名稱及土壤濕度。「侵蝕前地形」仍使用高度配色。「生態分布」保留分類色與凸顯功能。
- JavaScript 語法及合成樣點配色檢查通過。網頁以種子 2124、基準陸地 28%、大陸延伸 75% 實測自然地形與生態分布讀值、保水力 0% 與 100% 的差異、侵蝕前切換和 1,153 × 769 PNG 預覽。僅調整網頁顯示及文件，未變更生成核心、重跑 Unity 測試或打包。

### 2026-12-27　土壤濕度與生態分布

- [WorldEcology](../Assets/WorldCore/WorldEcology.cs) 接在年度河湖水量後，輸出土壤濕度指數、河湖補水加分、14 種陸地生態和海湖兩類水域。依降雨、蒸發、坡度及水源估算可利用水分，高差和距離限制補水。依濕度、高度、溫度等條件分類，不套用 Unity 原有配額。尚未模擬季節、地下水、土壤鹽度或植被演替。
- [操作與資料格式](../WorldLab/README.md) 使用 `ecology=true` 與 `new WorldRaster(field, width, height, ecology: true)`，自動包含水量與氣候。新增「生態」面板和「土壤濕度」「生態分布」圖層。陸地占比排除海湖，點色塊可凸顯單一類別。原「濕度」改名為「空氣濕度」。
- 實際操作網頁驗證圖層、占比、凸顯和補水設定。種子 2124、基準陸地 28%、大陸延伸 75%，其餘預設。右上方大陸東側海拔 54 m、年雨量 281 mm 的樣點，河湖補水從 0% 調到 100% 後，土壤濕度從 19 升到 73，灌叢變為綠洲。API 另驗證乾旱、不同保水力、極端長寬比與舊格式。
- 核心、Web Release 編譯與 JavaScript 語法檢查通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 139 項通過、0 失敗、0 略過。結果見 `Logs/WorldLab-ecology-results.xml` 和 `Logs/WorldLab-ecology-tests.log`。未手動操作 Unity 編輯器或完整打包。

### 2026-12-27　降雨、蒸發與河湖水量

- [WorldWaterBalance](../Assets/WorldCore/WorldWaterBalance.cs) 以年降雨、氣溫、相對濕度和蒸發強度估算逕流。窪地匯集上游來水，按湖床高度與湖面蒸發估算水位，滿溢後才向下游供水。湖面回饋氣候一次。侵蝕維持既有結果，方便同地形比較。尚未模擬季節、地下水或河道沿途蒸發。複雜窪地以共用溢流高程的連通區近似。
- [網頁與核心用法](../WorldLab/README.md) 採 `balance=true` 與 `waterBalance: true`，自動啟用水文和氣候。舊呼叫方式維持原有格式與均勻供水。左側「氣候」增加蒸發強度，與「河湖」共用水文統計。「水系」顯示青綠外流湖、紫色內流湖與年均流量。「生成機制分析」增加「水分收支」。
- 實測種子 2124、基準陸地 28%、大陸延伸 75%，其餘預設。蒸發強度 0%、100%、200% 時，可見湖泊依序 153、121、61 座，其中內流湖 0、18、24 座，可見河道約 36,746、16,792、7,913 km。實際操作網頁切換圖層、滑桿、湖泊讀值與統計。API 另驗證零水氣、零蒸發守恆、極端長寬比和舊格式。
- 核心、Web Release 編譯與 JavaScript 語法檢查通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 137 項通過、0 失敗、0 略過。結果見 `Logs/WorldLab-balance-results.xml` 和 `Logs/WorldLab-balance-tests.log`。未手動操作 Unity 編輯器或完整打包。

### 2026-12-27　氣溫、降雨與相對濕度

- [WorldClimate](../Assets/WorldCore/WorldClimate.cs) 使用侵蝕後地形與湖面，依南北位置、海拔及海湖調節估算年均氣溫。依盛行風與四個次要方向輸送水氣，產生迎風降雨、背風雨影和空氣相對濕度。無時間推進。河網仍採均勻供水，降雨尚未改變流量或湖泊水位，土壤水分與生態分區留待後續。
- [網頁與 API](../WorldLab/README.md) 在「氣候」組調整參數，在「日常探索」切換氣溫、降雨、濕度。網頁採用 `climate=true`，獨立核心用 `new WorldRaster(field, width, height, climate: true)`，兩者都會啟用水文。未啟用氣候的呼叫保留原有溫度與輸出格式。
- 網頁實測種子 2124、基準陸地 28%、大陸延伸 75%，其餘預設。右下方大陸北側海拔 216 m 的樣點，西風改為東風後，年雨量由 534 增至 4,352 mm，相對濕度由 33% 升至 73%，氣溫維持 24.3°C。API 另驗證反轉風向不改變地形與河網、零水氣、極端尺寸與溫度、舊格式。
- 核心與 Web Release 編譯通過，JavaScript 語法檢查通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 135 項通過、0 失敗、0 略過。結果見 `Logs/WorldLab-climate-results.xml` 和 `Logs/WorldLab-climate-tests.log`。未手動操作 Unity 編輯器或完整打包。

### 2026-12-27　網頁圖層分類

- [地圖上方的圖層列](../WorldLab/README.md) 分為「日常探索」（自然地形、海拔、水系、氣溫）與「生成機制分析」（地殼、板塊、構造升降、侵蝕）。兩組各自記住本頁上次選取的圖層，預設顯示自然地形。
- 已實測桌面與窄版切換、疊圖選項和放大後的定位，修正提示文字換行時會重設縮放的問題。僅變更網頁介面與文件，JavaScript 語法檢查通過。未變更 C# 核心或重跑 Unity 測試。

### 2026-12-27　河谷侵蝕、河湖與網頁分組

- [WorldHydrology](../Assets/WorldCore/WorldHydrology.cs) 從外海判定連通水域，計算集水面積後依坡降、集水面積和取樣距離下切河谷，再重算河道與湖面。湖泊依同一溢流水位的連通淹水範圍計數。保留原始海拔與下游索引，氣溫按侵蝕後地面或湖面調整。供水均勻、湖泊蓄滿，尚未模擬局部降雨、蒸發、季節、泥沙輸送或三角洲。
- [網頁與 API](../WorldLab/README.md) 用 `water=true` 啟用新版排水。獨立核心使用 `new WorldRaster(field, width, height, hydrology: true)`。原有 Unity 編輯器維持原本流程。新增「水系」「侵蝕」圖層、湖泊開關及侵蝕前地形對照。左側按世界、大陸、海岸、板塊、山系、河湖分組，海岸比較移入海岸組，較矮的桌面視窗採緊湊排版。
- 已實測網頁分組、低高度與窄版排版、湖泊開關、湖深讀值、比較、重新生成及 PNG 匯出預覽。種子 2124、基準 28%、大陸延伸 75%，其餘預設，1,153 × 769 取樣下有 153 座湖、湖面約 183,457 km²、可見河道約 27,505 km。侵蝕歸零時，同一地圖有 202 座湖。API 另測多個種子、極端長寬、參數上下限與舊版格式。
- 核心與 Web Release 編譯通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 133 項通過、0 失敗、0 略過。結果見 `Logs/WorldLab-water-results.xml` 和 `Logs/WorldLab-water-tests.log`。未手動操作 Unity 編輯器或完整打包。

### 2026-12-27　海岸線、半島與群島

- [Coastline](../Assets/WorldCore/Coastline.cs) 沿基準海岸找出朝海方向，生成彎曲、漸縮的半島與近岸島鏈，加入多尺度的海灣和岬角。模式 6 重新校準基準陸地比例，保留地殼和板塊配置。海溝下切隨近岸水深漸弱，避免把露出水面的島嶼標成海溝。尚未模擬海浪、侵蝕與沉積。
- [網頁](../WorldLab/README.md) 比較列只留模式 5「細化前」與預設模式 6「細化後」。舊模式 0～4 仍可由核心呼叫。新增海岸曲折度、半島延伸程度和群島密度，全設為零可還原模式 5。已實測三項歸零與全開、重設、比較時保留圖層和升降圖。
- 種子 2124、基準 28%、大陸延伸 75%，其餘預設。瀏覽器實測陸地 30.1% → 30.3%，全圖 3.1% 的面積跨過海平面。兩版最高 7,785 m、最低 −6,038 m。關閉板塊活動後，模式 6 實測陸地 27.99%。本機 API 另驗證多組種子、極端長寬、外海帶、海溝成因和水域無河流。
- 核心與 Web Release 編譯通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 129 項通過、0 失敗、0 略過，見 `Logs/WorldLab-coasts-results.xml` 和 `Logs/WorldLab-coasts-tests.log`。未手動操作 Unity 編輯器或完整打包。後續可處理侵蝕與河湖。

### 2026-12-27　構造地形自然化

- 預設改為模式 5「自然化」，模式 4「造山與海溝」保留供同種子比較。[NaturalBelt](../Assets/WorldCore/NaturalBelt.cs) 在活動交界沿線配置互相重疊的山群、支脈、山麓、海溝與島弧，各段走向、寬度與升降強度不同。老化程度採靜態區域分布，未模擬長期侵蝕或板塊歷史。
- [操作與參數](../WorldLab/README.md) 加入構造帶寬度、山系連續度與山系老化程度。瀏覽器實測三項調整、重新生成、模式切換與構造升降圖。種子 2124、基準 28%、延伸 75%，其餘預設，模式 4 和 5 的實際陸地分別為 33.8% 和 30.1%。模式 5 最高 7,785 m、最低 −6,038 m。
- 核心與 Web Release 編譯通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 121 項通過，0 失敗、0 略過。結果見 `Logs/WorldLab-belts-results.xml` 和 `Logs/WorldLab-belts-tests.log`。未手動操作 Unity 編輯器或完整打包。
- 後續可先細化海岸、半島與群島，再處理侵蝕與河湖。

### 2026-12-26　板塊造山與海溝

- 當時預設模式 4「造山與海溝」。[PlateField](../Assets/WorldCore/PlateField.cs) 裁出加權分區的共同交界，[TectonicRelief](../Assets/WorldCore/TectonicRelief.cs) 沿線取樣兩側地殼，依相對運動產生碰撞山系、沿岸山脈、海溝、島弧、裂谷和洋脊。洋洋隱沒方向採種子決定的近似，錯動暫不產生垂直位移。模式 2 保留為「簡易升降」。
- [操作與資料格式](../WorldLab/README.md) 增加造山及海溝振幅與「構造升降」圖層。比較模式 4 和模式 1 的最終海拔差，靜止時海拔與排水相同。河網用的正規化值在極深海床設下限，原始海拔保留完整深度。
- 瀏覽器實測種子 2124、基準 28%、延伸 75%，其餘預設值。「僅地殼」陸地 28.0%，「簡易升降」27.3%，「造山與海溝」33.8%，最高 6,176 m、最低 −6,494 m。實測開關交界、升降讀值、造山與海溝分別歸零及零活動。API 驗證四邊外海、極端長寬與參數、重現性、舊格式及升降值。
- 核心及 Web Release 編譯通過，Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 116 項通過、0 失敗、0 略過，見 `Logs/WorldLab-relief-results.xml` 和 `Logs/WorldLab-relief-tests.log`。未手動操作 Unity 編輯器或完整打包。
- [路線圖 #1](https://github.com/louisalflame/TileWorldFantasy/issues/1) 後續順序為細化海岸、半島與群島，再處理侵蝕與河湖。

### 2026-12-26　大陸基本輪廓與基準陸地比例

- [ContinentShape](../Assets/WorldCore/ContinentShape.cs) 使用有方向、轉折、漸縮和分支的陸塊，多個核心可往各自的區域中心聚集。[WorldField](../Assets/WorldCore/WorldField.cs) 以獨立的錯位取樣估算海岸門檻，再套用海平面與現有板塊運動。基準最多為固定外海內側面積的 90%。[網頁操作與對照方式](../WorldLab/README.md)。
- 種子 2124 預設基準 35%，「僅地殼」實測 35.0%，加入板塊運動後 32.9%，「舊輪廓」30.7%。瀏覽器實測切換、重設、核心聚集及延伸。僅地殼基準設 28% 時，延伸 0% 與 100% 都顯示 28.0%。本機 API 七組直橫幅及方形案例中，僅地殼的實際面積距有效基準均小於 0.4 個百分點，四邊外海保持水域。
- 獨立核心與 Web Release 編譯通過。Unity 6000.0.76f1 獨立副本 `WorldGenerationRegressionTests` EditMode 112 項通過，0 失敗、0 略過。結果為 `Logs/WorldLab-shapes-results.xml` 與 `Logs/WorldLab-shapes-tests.log`。未手動操作 Unity 編輯器或打包。
- [路線圖 #1](https://github.com/louisalflame/TileWorldFantasy/issues/1) 下一步為區分地殼組合的板塊造山與海溝，再細化海岸、半島與島弧，接著處理侵蝕與河湖。

### 2026-12-26　地殼與初步板塊運動（改善輪廓前）

- [路線圖 #1](https://github.com/louisalflame/TileWorldFantasy/issues/1) 第二階段已在本機加入大陸核心、附屬陸塊、聚集度、海盆和地殼圖層。第三階段先加入聚合抬升與分離下沉，依位置混合附近板塊對的相對運動。仍待區分地殼組合對造山、隱沒和島弧的影響。陸地比例目前量測實際結果，尚未校正到指定比例。
- 網頁比較原版、僅地殼、地殼加板塊運動。預設種子 2124 實測陸地分別為 37.2%、35.6%、30.7%。後兩者海陸互換 6.8%。獨立核心與 Web Release 編譯通過，Unity 6000.0.76f1 獨立副本 EditMode 通過 105 項，0 失敗、0 略過，見 `Logs/WorldLab-crust-results.xml`。已實測網頁模式切換與地殼預覽，未打包或操作 Unity 編輯器。

### 2026-12-26　靜態板塊預覽（加入地殼前）

- [路線圖 #1](https://github.com/louisalflame/TileWorldFantasy/issues/1) 第一階段已在本機完成。[PlateField](../Assets/WorldCore/PlateField.cs) 由世界種子與尺寸建立一次。網頁可調整數量、大小差異、活動強度並查看交界和相對運動。分類用板塊中心連線近似法向。下一步為獨立的大陸地殼分布，再接構造地形。現有地形與水文保持原樣。
- 預設種子 2124，3600 × 2400 km，12 塊，大小差異 55%，活動強度 100%，其餘預設值。加入板塊前後的自然地形 PNG 雜湊相同。瀏覽器實測切換圖層、交界、箭頭、縮放、活動歸零、重設、重新生成與 PNG 下載。API 驗證重現性、舊格式、非法參數與極端直橫幅。
- 獨立核心與 Web Release 編譯通過，Unity **6000.0.76f1** 獨立副本 `WorldGenerationRegressionTests` EditMode **104 項通過，0 失敗、0 略過**。見本機 `Logs/WorldLab-plates-results.xml` 與 `Logs/WorldLab-plates-tests.log`。未手動操作 Unity 編輯器或打包。

### 2026-12-26　網頁預覽與共用 C# 核心（加入板塊前）

- 使用 .NET 8 SDK，雙擊 [Start-WorldLab.cmd](../Start-WorldLab.cmd) 或執行 `dotnet run --project WorldLab/Web -c Release`，開啟 [本機預覽](http://127.0.0.1:5274/)。詳見 [WorldLab 說明](../WorldLab/README.md)。
- [Assets/WorldCore](../Assets/WorldCore) 由無引擎參照的 Unity asmdef 與獨立 .NET Standard 2.1 專案共用。WorldField 提供連續座標查詢，WorldRaster 取樣後排水。既有 Unity RiverGenerator 保留介面及驗證，排水實作移至 RiverRouting。
- 網頁提供新地形、簡化氣溫、均勻供水河流與 PNG 匯出。未接入原有生態配額、濕度、人口、魔力或 Unity 存檔。兩條路徑使用不同地形雜訊，相同種子不代表相同地圖。
- 已完成 Release 編譯，獨立副本 Unity **6000.0.76f1** EditMode 回歸 **96 項通過，0 失敗、0 略過**。記錄在忽略的 `Logs/WorldLab-results.xml` 與 `Logs/WorldLab-tests.log`。已在瀏覽器實測換種子、改尺寸、重新生成、換圖層、河流開關、縮放及 PNG 預覽與下載，另核對 API 的重現性、不同長寬比、四邊水域與不合法尺寸。未操作 Unity 編輯器介面或完整打包。

### 既有 Unity 入口

Unity **6000.0.76f1** 操作入口為 **Editor > WorldMapEditor**，原有完整生成流程在
`Assets/Script/Meta/Editor/WorldMapEditor.cs`。
`WorldMap.cs` 仍是未接通的執行期骨架，不能當成完整生成入口。
展示場景 `Assets/Script/Meta/Edtitor/EditScene.unity` 尚保留；Build Settings 沒有正式建置場景。

## 2026-12-12　Unity 生成器改動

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

## Unity 架構導覽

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

## 既有 Unity 待辦與限制

- 執行期 `WorldMap.Initialize()` 尚未整合完整流程、`IWorldMap` 仍為空介面。
- `TileUnit.Population` 與 `TileDataUnit.Populations` 尚未統一，前者仍為零。
- Biome 預覽仍用地形色階，尚未改為 `BiomeData.Color`。
- 氣候採分類配額，尚未加入海流、盛行風、雨影或溫度隨高度遞減的物理模型。
- 河流尚無降雨分布權重、湖泊顯示、侵蝕、河床切削與三角洲；窪地流向描述的是填滿後水面排水。
- 大圖的排序、整圖迴圈、預覽與序列化仍可能阻塞主執行緒，需另行量測。
- 正式場景、回合、角色移動、戰鬥、AI 與勝敗流程尚未實作。
