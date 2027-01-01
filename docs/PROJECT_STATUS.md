# TileWorldFantasy 專案現況

更新日期：2027-01-02（Asia/Taipei）

另見 [靜態世界生成研究筆記](research/planet-simulation/README.md)（2026-12-26），對照地形、氣溫濕度、生態與河流的設計。實作進度以本頁和程式為準。

## 目前定位與入口

目前先做能調參、生成與探索的奇幻地圖工具，供故事發想及未來 Unity 遊戲使用。世界採平面連續公里座標，邊緣保留水域，格網用於取樣與排水。手繪編輯、魔力改變環境、特殊山河命名均留待後續。

### 2027-01-02　無屬性魔力分布

- [魔力分布](../WorldLab/README.md#無屬性魔力) 混合活動板塊邊界與獨立生成的地脈、源泉。地脈交會處可疊加濃度，陸地和水域都有魔力。尚未加入屬性、生態影響或特殊資源轉化。
- 「生成設定 → 魔力」可調世界魔力濃度、地脈密度、魔力源泉密度與魔力擴散範圍。「地圖資料 → 魔力」提供五級面積比例、地圖點選、標記開關與源泉定位。標準世界種子 2124 取樣 1,153 × 769，平均魔力 51.2，地脈 19 條、源泉 24 處。
- 當前設定檔版本為 `worldlab-magic-v1`，共 51 個設定欄位。以 Node 執行網頁儲存與解析程式，驗證內容往返及拒絕舊版、缺欄與無效值。四種預設開關魔力前後，既有格網欄位逐位元組一致，礦藏清單相同。
- Web Release 建置及 JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 182 項通過、0 失敗、0 略過，見 `Logs/WorldLab-magic-results.xml`。瀏覽器實測等級凸顯、標記切換、海陸源泉定位、切換資源圖層與零魔力重新生成。未操作 Unity 編輯器介面或完整打包。

### 2027-01-02　資源集中度與海床礦藏

- [地底資源](../WorldLab/README.md#地底資源) 新增「資源集中度」0～100%，預設 40%。每種資源使用獨立的連續雜訊場調整選址權重。海洋地殼另有少量鐵、銅、金、銀和硫磺，海上油田保留在大陸棚。海床礦藏可單獨篩選，顯示海底地貌、板塊和水深。
- 本機服務及網頁須同步更新。設定檔為 `worldlab-marine-resources-v1`、47 欄，新增 `resourceConcentration`。記憶體測試確認可儲存、讀回及拒絕異版和無效值。
- 種子 2124、1,153 × 769 取樣。四種預設各比較集中度 0%、40%、100%，各類陸地、海床礦藏數量與取樣陣列在同一預設內均維持一致。標準預設共 226 處，陸地 196 處、海床 30 處（含 7 處油田）。陸地上相距不到 300 km 的同種礦藏配對數依序為 184、454、750。
- 核心與 Web Release 建置及 JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 178 項通過、0 失敗、0 略過，見 `Logs/WorldLab-marine-resources-results.xml`。瀏覽器實測海陸、種類及深度篩選、海床礦藏點選、集中度調整和重新生成。未操作 Unity 編輯器介面或完整打包。

### 2027-01-02　十種基礎地底資源

- [地底資源](../WorldLab/README.md#地底資源) 提供密度、規模、稀有資源比例及十種資源開關。從「地圖資料 → 資源」按種類與深度篩選，查看單一礦藏的三級規模、豐富度、深度和面積。魔力轉化特殊資源留待後續。
- [WorldResources](../Assets/WorldCore/WorldResources.cs) 依最終地形、火山、沉積與大陸棚選址。核心和 API 使用 `resources`，網頁從 `deposits` 讀取礦藏。設定檔更新為 `worldlab-resources-v1`、46 欄，只讀目前版本。需同步重啟服務並載入新版網頁。
- 種子 2124、1,153 × 769 取樣，標準、群島、乾燥、冰封各有 203、143、206、203 處礦藏。四種預設均核對連通範圍、同深度不重疊、海上油田及水域排除。標準預設開關資源時原有取樣陣列逐位元組相同。
- 核心與 Web Release 建置、JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 177 項通過，0 失敗、0 略過，見 `Logs/WorldLab-resources-results.xml`。瀏覽器實測桌面和 320 px 窄版的礦藏選取、深度與種類篩選、定位及修改後重生。設定檔以記憶體測試匯出、讀回、拒絕異版與無效值，未確認瀏覽器實際檔案下載及重新匯入。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　依密度辨識島群

- [大陸與島嶼](../WorldLab/README.md#分類規則) 改為從至少 5 座達到面積門檻的島嶼辨識密集區。鄰近碎島可以加入，分散的兩三座島列入「零散島嶼」。沿用逐島查詢、整群凸顯與 `landRegions` 格式，未新增生成參數。
- 種子 2124、1,153 × 769 取樣。標準預設由 16 群改為 2 群（12 與 7 座），另有 46 座零散島嶼。群島預設由 16 群改為 11 群（共 340 座），另有 55 座零散島嶼。兩張圖逐島核對面積、中心及外接範圍未變。四種預設均核對陸塊歸屬無重複或遺漏、總面積和群內最高點。
- 核心與 Web Release 建置、JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 174 項通過，0 失敗、0 略過，見 `Logs/WorldLab-island-density-results.xml`。瀏覽器實測兩種預設的群組凸顯、單島選取和零散島嶼清單。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　地形分區

- 在「地圖資料 → 地形」或「日常探索 → 地形分區」查看[平原、丘陵、山地、高原及盆地](../WorldLab/README.md#地形分區)。點清單凸顯全圖同類地形，點地圖查看單一連通區的面積、平均海拔、年均氣溫、年降雨量及前三種生態。點水域或再點同一區可取消選取。
- [WorldTerrainZones](../Assets/WorldCore/WorldTerrainZones.cs) 以同一陸塊的局部起伏、平均海拔和周圍高地估算分區，排除海洋和湖面。核心及 API 的 `terrainZones` 選項會啟用陸塊分析，在陸塊最高點索引後追加每格一個位元組。網頁和服務需同步更新。未新增生成參數或變更設定檔格式。
- 四種預設以種子 2124、1,153 × 769 取樣核對，五類總面積與陸地生態總面積相符。開關分區時，原有取樣陣列與中繼資料逐位元組一致。
- 核心及 Web Release 建置、JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 171 項通過，0 失敗、0 略過，見 `Logs/WorldLab-terrain-zones-results.xml`。瀏覽器實測桌面與 320 px 窄版的分類凸顯、單區摘要、清除選取、圖層切換與重新生成。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　大陸、島群與獨立島嶼

- [大陸與島嶼](../WorldLab/README.md#大陸與島嶼) 改為分類查詢，取代先前的「其他小島」。大陸門檻為全圖面積的 5%。依海岸最近距離、島嶼面積和整群跨度分群。島群可凸顯整群、展開逐島查看、查最大島嶼或定位全群最高點。清單先列各類與各群前 6 項。
- 核心 `WorldLandmasses.Regions` 與網頁 API 的 `landRegions` 共用陸塊最高點索引。需同步更新本機服務與網頁。生成參數及設定檔版本維持不變。
- 種子 2124、1,153 × 769 取樣。標準預設有 2 塊大陸、16 個島群（46 座島）和 19 座獨立島嶼。群島預設有 0 塊大陸、16 個島群（378 座島）和 17 座獨立島嶼。兩組核對分類面積、群內生態、最高點及最大島嶼，原有生成陣列與中繼資料維持一致。
- 核心及 Web Release 建置、JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 168 項通過、0 失敗、0 略過，見 `Logs/WorldLab-island-groups-final-results.xml`。瀏覽器實測桌面與 320 px 窄版，涵蓋整群選取、單島與所屬群組切換、獨立島嶼、最高點定位、重新生成及 97 座島的清單收合。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　大陸與主要島嶼查詢

- [地圖資料 → 大陸與島嶼](../WorldLab/README.md#大陸與島嶼) 可從清單或自然地形點選陸塊，查看扣除湖面的面積、最高點及前三種陸地生態占比。先列前 8 個主要陸塊，其餘可展開。占全圖陸地未滿 0.1% 的小島合併顯示，地圖可逐島選取。
- [WorldLandmasses](../Assets/WorldCore/WorldLandmasses.cs) 依最終海岸做四鄰連通分析，內陸湖連通兩岸。核心與網頁 API 選項 `landmasses` 會啟用生態，追加每格最高點索引。需使用更新後的本機服務。生成規則、42 欄設定與設定檔版本不變。
- 種子 2124、1,153 × 769 取樣，標準預設共 67 個陸塊、陸地約 3,102,168 km²，群島預設共 395 個、約 1,561,289 km²。兩組核對陸地加總、最高點及相鄰連通，開關查詢時扣除新增索引後的 API 回應逐位元組一致。
- 核心與 Web Release 建置、JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 166 項通過，0 失敗、0 略過，見 `Logs/WorldLab-landmasses-results.xml`。瀏覽器實測桌面與 320 px 窄版的清單及地圖點選、最高點定位、清除、切換預設並重生、未套用編輯值保留及原岩漿海定位。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　繪境側欄分組

- [網頁側欄](../WorldLab/README.md) 分為「生成設定」與「地圖資料」。預設從「世界」編輯種子、預設和尺寸，海平面與外海寬度移到「海洋」。38 個滑桿統一排列，黃點標示有未套用修改的分類。生成規則、設定欄位與檔案版本不變。
- 「地圖資料」集中顯示海洋、火山、河湖、生態。河湖可切換水系、流域和沉積。點地圖上方圖層會開啟相關分類，切回設定可繼續編輯，重新生成會保留面板。
- 瀏覽器實測桌面與窄螢幕、圖層切換、海底地貌與生態凸顯、岩漿海選取、無效尺寸提示、氣候調整及群島預設重生。核心與網頁 Release 建置及 JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 163 項通過，0 失敗、0 略過，見 `Logs/WorldLab-sidebar-retry-results.xml`。未操作 Unity 編輯器介面或完整打包。

### 2027-01-01　火山輪廓與植被

- [火山地形](../WorldLab/README.md#火山地形與熱泉) 加入多尺度扭曲、不對稱坡面、放射狀侵蝕谷、寄生火山和崩塌缺口。火山年齡影響侵蝕程度。火山荒地依火山口輪廓與下坡路徑延伸，岩漿池使用相同的變形口緣檢查範圍。寄生火山計入主山體。參數維持 42 欄，生成器更新為 `worldlab-volcanic-relief-v1`。
- 標準種子 2124、1153 × 769 取樣有 72 座火山、2 座岩漿湖與 2 片岩漿海。瀏覽器實測兩處岩漿海定位、自然地形、生態分布和海拔與水深圖層。核心 Release 建置、JavaScript 語法及設定檔存讀檢查通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 163 項全數通過，見 `Logs/WorldLab-volcanic-relief-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-31　岩漿湖與岩漿海

- [岩漿湖與岩漿海](../WorldLab/README.md#岩漿湖與岩漿海) 依陸上活火山與實際凹地生成，獨立於一般湖泊、河道與淡水補給。重新計算生成地表的排水時傳入 `WorldField` 保留火山來源。設定檔改用 `worldlab-lava-v1`，維持 42 欄。
- 標準種子 2124 在 1153 × 769 取樣有 4 座岩漿湖與 2 片岩漿海。瀏覽器實測山系面板篩選、逐處定位、自然地形及游標讀值。Release 建置、JavaScript 語法與 Node 設定檔存讀驗證通過。Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 162 項全數通過，見 `Logs/WorldLab-lava-reroute-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-31　火山地形與深海熱泉

- [火山系統](../WorldLab/README.md#火山地形與熱泉) 在模式 5、6 使用公里座標生成錐狀火山、盾狀火山及破火山口，影響氣候與排水。山系面板新增火山密度與火山規模，生成機制分析新增火山活動。陸地生態 24 類，水域生態 22 類。岩漿湖留待討論。
- 標準種子 2124、1153 × 769 取樣有 72 座火山，含 12 座海底火山、5 座火山島，另有 22 處熱泉。設定檔改為 `worldlab-volcanoes-v1`，只接受當前 42 欄。
- 核心與網頁 Release 建置通過。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 160 項全數通過，見 `Logs/WorldLab-volcanoes-results.xml`。瀏覽器確認火山島讀值、海底火山與熱泉凸顯、密度歸零重生。Node 驗證設定檔往返與拒絕缺欄、舊版。未操作 Unity 介面或完整打包。

### 2026-12-30　紅樹林海岸帶

- 陸地生態 23 類，水域生態 20 類。紅樹林改為「海岸與河口」第六種棲地，海岸編號 6，底層保留陸地植被。河口核心優先，外圍林帶依溫度、土壤濕度、坡度、海拔、補水及沉積延伸。核心與網頁需同步更新，設定欄位維持 40 項。
- 標準種子 2124、1153 × 769 取樣有 2,152 格紅樹林，其中 481 格未直接臨海。瀏覽器確認紅樹林及河口可分別凸顯。Release 建置無警告或錯誤，Unity 6000.0.76f1 EditMode `WorldGenerationRegressionTests` 158 項全數通過，見 `Logs/WorldLab-mangroves-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　陸地生態說明

- 24 種陸地生態皆可停留查看面積與判定條件，點選凸顯後面板下方保留說明。僅更新網頁顯示，生成規則與設定檔版本不變。

### 2026-12-30　海岸、淺海與深海棲地

- [水域生態](../WorldLab/README.md#水域生態) 現有五組共 19 類。海岸新增礫石灘、泥灘。淺海新增海草床、海藻森林。深海拆成平原、斜坡、海山、海底峽谷與海溝。分組面積各自計算。水域與海岸編號調整，核心與網頁需一併更新。設定欄位維持 40 項。
- 先略過環境特徵。深海熱泉待開發火山地形時一併處理。
- 標準種子 2124 出現全部 19 類。已在瀏覽器切換各新增類別並確認海溝水深。核心及網頁 Release 建置 0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 157 項全數通過，見 `Logs/WorldLab-marine-habitats-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　海岸與河口生態帶

- [水域生態](../WorldLab/README.md#水域生態) 改用陸側生態帶。先依入海流量、輸砂和沉積劃定河口，再依岸坡和沿途高差向內陸延伸岩礁與沙灘。海岸陣列新增值 3 代表河口帶，三類互斥，保留原陸地生態及河道，不增加參數。
- 標準種子 2124、1,153 × 769 取樣下，岩礁 2,774 格、沙灘 19,648 格、河口 2,166 格。三類共 240,117 km²。自然地形和水域生態使用相同的游標取樣方式。已在瀏覽器核對面積、逐項凸顯和同一格河口讀值。
- 核心及網頁 Release 建置 0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 157 項全數通過，含海岸連通性及河湖遮罩測試，見 `Logs/WorldLab-coastal-belts-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　可調整盛行風占比

- 「氣候」面板在「盛行風」下方新增 [盛行風占比](../WorldLab/README.md#氣溫降雨與空氣濕度) `prevailingWindPercent`，40～100%，預設 60%，網頁每次調整 5 個百分點。剩餘比例由反向風、左側風和右側風按 2：1：1 分配。占比超過 60% 後逐步減少盛行風偏轉，100% 時只有單一風向。
- 固定山脈測試涵蓋三種風向、兩種水氣供應量與四種盛行風占比。相同風向和水氣供應下，全圖面積加權年均雨量差異小於 0.01 mm。完整生成種子 2124 時，40%、60%、80%、100% 的年均雨量分別為 760.40、761.63、761.85、762.37 mm，差異包含湖面與沉積回饋。預設 60% 的降雨、相對濕度、土壤、生態、湖深和流量陣列與調整前一致。
- 已在瀏覽器確認即時比例、重新生成，以及儲存 40% 設定、改為 100% 後讀回原檔。核心與網頁 Release 建置 0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 157 項全數通過，見 `Logs/WorldLab-wind-share-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　季節性風向與全圖雨量校準

- [年度氣候](../WorldLab/README.md#氣溫降雨與空氣濕度) 按盛行風 60%、反向風 20%、側風各 10% 計算降雨和相對濕度。沿用原本的盛行風設定，未增加參數。尚未分月模擬氣候或蓄水。
- [WorldClimate](../Assets/WorldCore/WorldClimate.cs) 在相同地形、湖面和水氣供應下，以原風向分布的全圖年雨量為基準。平滑後按取樣面積加權，等比例校準新雨量再計算水量收支。固定山脈測試保留超過兩倍的迎背風雨量差，背風坡由年雨量約 179 mm 增至 478 mm。
- 12 個種子使用標準預設、1,153 × 769 取樣，完整重算湖泊和泥沙。含海域的全圖年均降雨從 754.59 降至 754.08 mm（−0.07%），單圖差異均低於 0.41%。西岸由 1,830 降至 1,469 mm，東岸由 420 升至 762 mm。沿岸取向西或向東 50 km 內遇海、另一方向未遇海的陸地。
- 同批種子的平均灌叢占比從 15.0% 降至 11.4%，濕潤草甸從 3.5% 升至 5.1%。平均湖泊面積減少 2.2%，年均入海流量減少 21.5%。保留既有生態分類與逕流計算。另比對群島、乾燥、冰封、北風和東南風。
- 核心及網頁 Release 建置通過，0 警告、0 錯誤。已在瀏覽器實測種子 2124 的西風、東風與降雨圖。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 156 項全數通過，見 `Logs/WorldLab-seasonal-winds-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　沿海增濕與水域生態凸顯

- [沿海近地增濕](../WorldLab/README.md#氣溫降雨與空氣濕度) 依附近海面比例、海拔、水氣供應與飽和程度調節，不限迎風面。近地濕度影響植被耗水，區域濕度維持原有水量結算。保留灌叢及其他分類門檻，沒有新增參數。
- 以標準預設和 1,153 × 769 取樣比較 12 個種子。沿格邊距海 16 格以內的陸地平均相對濕度由 52.1% 升至 57.6%，全陸地灌叢平均占比由 15.2% 降至 15.0%。各種子的降雨、潛在蒸發、湖深與流量陣列逐位元一致。
- 水域生態圖依流量畫河口圓點，依岸坡調整岩礁與沙灘色帶寬度。凸顯時維持尺寸，岸線與河段統計不變。流域下游路徑沿用支流與主河原寬。
- 核心及網頁 Release 建置通過，0 警告、0 錯誤。已在瀏覽器確認相對濕度圖、水域生態凸顯與支流追蹤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 153 項全數通過，見 `Logs/WorldLab-coastal-humidity-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　海岸生態、陸地分組與圖層整理

- [水域生態](../WorldLab/README.md#水域生態) 現有河流、湖泊、海岸、海洋四組共 11 類。岩礁與沙灘依岸坡推估，按陸海共邊的長度計算占比。河口仍可與海岸並存。海洋保留珊瑚礁、淺海、深海三類。核心新增 `WorldAquatic.Coasts`，`aquatic=true` 回傳水域和海岸兩個位元組陣列，需一併更新核心與網頁。
- 陸地生態分為草原與莽原、森林、河岸與濕地、乾旱地帶、寒地與高山。組別與各類別統一按全部陸地面積顯示占比。
- [日常探索](../WorldLab/README.md#地圖圖層) 的「海拔與水深」合併顯示陸地與水域，固定坡面陰影，移除等深線。氣溫、降雨、空氣濕度、土壤濕度移到「生成機制分析」。檢視土壤濕度後返回生態分布，保留先前的水域選取。
- 核心與網頁 Release 建置通過，0 警告、0 錯誤。瀏覽器實測桌面及窄版工具列、湖泊讀值、地貌與生態凸顯、跨分類切換及重新生成。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 151 項全數通過，見 `Logs/WorldLab-coast-habitats-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　繪境只支援目前版本的設定檔

- 依使用者決定，[世界設定檔](../WorldLab/README.md#世界設定檔) 只維護目前版本的儲存與讀取。除非使用者明確要求開始維護舊存檔，否則不新增舊版讀取、遷移或重現舊結果的程式。下方的舊版支援說明是歷史紀錄。
- 目前使用格式 1、生成器 `worldlab-volcanic-relief-v1`、地形模式 6 和完整 42 欄參數。已移除舊設定轉換、舊版補水與植被分類、網頁對不完整圖層資料的降級處理。核心的獨立地形分析模式與原 Unity 地圖存檔不受影響。
- 瀏覽器實測將森林形成傾向 105% 的自訂檔下載後，先載入標準檔再讀回自訂檔，確認參數與地形摘要還原，水域生態及海床圖層正常。版本與地形模式不符時，地圖和未套用值維持原狀。
- 核心與網頁 Release 建置通過，0 警告、0 錯誤。三組種子在清理前後的土壤、補水、陸地與水域生態資料一致。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 150 項全數通過，見 `Logs/WorldLab-current-settings-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　水域生態

- [水域生態](../WorldLab/README.md#水域生態) 在「生態」面板內與陸地生態切換，提供河流 3 種、湖泊 3 種和海洋 4 種。河流按可見河長計算占比，湖泊與海洋各自按面積計算。可逐類凸顯，指向「自然地形」或水域生態圖可讀取分類。
- [WorldAquatic](../Assets/WorldCore/WorldAquatic.cs) 使用最終水文、氣候與海床估算棲地。鹽湖依內流湖的蒸發與降雨推估，珊瑚礁限於水深 1～30 m 的暖淺海並避開河口，岩礁海岸依岸坡推估。未模擬鹽度、海水溫度、岩性與洋流。沒新增參數或改變設定檔格式。
- 網頁 JSON 儲存種子、生成參數、版本與取樣尺寸，讀取時重新生成。
- 核心與網頁 Release 建置通過，0 警告、0 錯誤。瀏覽器實測十類凸顯及游標讀值。下載種子 2124 的設定檔，換成另一個世界再載入，地形摘要與十類統計皆一致。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 150 項全數通過，見 `Logs/WorldLab-aquatic-final-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　大陸與海洋面板

- 「大陸」分成「大陸輪廓」五項與「海岸與群島」三項，八列都將名稱、滑桿及數值排在同一行。原「海岸」改名為「海洋」，集中顯示水深與海底地貌分析。生成參數及設定檔格式維持不變。
- 點「水深」會開啟「海洋」。重新生成或切換等深線等顯示選項時，保留目前的側欄面板，方便對照地圖連續調參。
- 瀏覽器實測 1280 × 720 可同時看到八個滑桿，另驗證舊海岸設定載入、地貌凸顯、修改參數與重新生成。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 148 項全數通過，見 `Logs/WorldLab-land-ui-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　海岸面板與地圖工具列

- [海岸面板](../WorldLab/README.md#海底地形與水深) 在各圖層都顯示目前世界的海洋與湖泊水深統計，新版海床另列地貌占比。點地貌可直接切換至水深圖並凸顯分布。移除東西向剖面、海岸比較與比較快取。
- 自然地形與海拔固定顯示河流和湖泊，移除河流、湖泊及侵蝕前地形三個勾選框。保留侵蝕分析圖層。模式 5 舊檔讀取時保持原海岸，調整海岸滑桿後再生成才採模式 6。
- 瀏覽器實測跨圖層查看海岸、地貌凸顯、沉積圖、舊海岸設定載入與調整後生成。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 148 項通過、0 失敗、0 略過，見 `Logs/WorldLab-coastal-ui-results.xml`。未操作 Unity 介面或完整打包。

### 2026-12-30　海底地形與水深分析

- [WorldSeafloor](../Assets/WorldCore/WorldSeafloor.cs) 在河湖與生態計算後細化連通海床，保留 40 m 以內的淺海與四周固定外海。依區域調整陸棚、陸坡與海盆，加入丘陵、海山鏈、河口延伸的海底峽谷及洋脊起伏。核心 `seafloor: true` 和 API `&seafloor=true` 會更新最終海床高程並提供地貌分類，網頁新版設定檔為 `worldlab-seafloor-v1`。舊檔保留原海床直到重新生成。
- [日常探索的水深圖層](../WorldLab/README.md#海底地形與水深) 可查看海洋與湖泊平均及最大水深、八種海底地貌占比、等深線、坡面陰影與東西剖面。點地貌可凸顯，點地圖選剖面。地貌採靜態近似。水域生態、洋流、水溫與鹽度尚未實作。
- [Issue #1](https://github.com/louisalflame/TileWorldFantasy/issues/1) 兩組驗收皆使用種子 2124、3,600 × 2,400 km、1,153 × 769 點。排除四周 65 km 外海帶，水深至少 3,000 m 的樣點與四鄰完全等深的比例，標準世界由 57.1% 降到 0%，基準陸地 28%、大陸延伸 75% 的世界由 57.0% 降到 0%。局部深海平原仍有緩坡。兩組深海四鄰絕對高差平均分別由 16.2 增至 26.7 m、16.7 增至 27.8 m。中央東西剖面相鄰海床樣點的絕對高差合計分別由 18.7 增至 22.4 km、29.6 增至 35.0 km。比對確認陸地、海岸、河湖、氣溫及生態維持一致。
- 核心與 Web Release 編譯通過，0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 148 項通過、0 失敗、0 略過，見 `Logs/WorldLab-seafloor-results.xml` 與 `Logs/WorldLab-seafloor-tests.log`。瀏覽器實測海洋與湖泊讀值、剖面、地貌凸顯、等深線、縮放、PNG 預覽及舊版設定讀取後重新生成。未操作 Unity 介面或完整打包。

### 2026-12-30　河湖補水與湖岸植被

- [河湖補水](../WorldLab/README.md#土壤濕度與生態分布) 保留四個生態參數。依上游流量、連通湖面面積及內流湖的降雨與蒸發調整補水來源，補水沿陸地傳遞並隨距離與高差遞減。平地綠帶較寬。森林形成時只採計三成補水加分，讓濕潤的岸地也能形成草甸。
- 標準種子 2124、新舊預設在 1,153 × 769 樣點比較。距湖面樣點 15 km 內的陸地，濕潤草甸由 2.4% 增至 10.3%，沙漠、半荒漠、灌叢、乾燥草原與莽原合計由 28.2% 降至 13.6%。全圖濕潤草甸由 2.7% 增至 4.1%。139 座湖泊合計約 156,719 km²。除土壤濕度、補水加分與生態編號以外的 API 資料逐位元組相同。
- 新設定檔為 `worldlab-riparian-v1`。原 `worldlab-vegetation-v1` 使用 `legacyWaterBonus: true` 保留舊補水，較早兩版仍保留 14 種生態。舊版標準世界 API 回應與升級前逐位元組相同。瀏覽器實測讀入上一版設定檔、重新生成後套用新版。
- 核心與 Web Release 編譯通過，0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 146 項通過、0 失敗、0 略過，見 `Logs/WorldLab-riparian-results.xml` 與 `Logs/WorldLab-riparian-tests.log`。未操作 Unity 介面或完整打包。

### 2026-12-29　24 種陸地生態與植被控制

- [WorldEcology](../Assets/WorldCore/WorldEcology.cs) 在河湖與土壤確定後，結合區域植被差異、沖積平原、河流流量與海岸位置分類。新增濕潤草甸、乾燥草原、疏林草原、河漫草甸、河岸林、半荒漠、針闊混合林、溫帶雨林、森林沼澤和紅樹林。紅樹林採溫暖低平的潮濕岸地近似，尚無潮汐和鹽度模擬。
- [生態面板](../WorldLab/README.md#土壤濕度與生態分布) 新增森林形成傾向（預設 100%）與植被分布尺度（預設 180 km）。自然地形與生態分布已同步著色。標準種子 2124 將森林傾向降至 65%，濕潤草甸由 82,754 km² 增至 231,709 km²，其餘地形、水文、氣候與土壤資料比對一致。
- 設定檔使用 `worldlab-vegetation-v1`，核心與 API 沿用原生態編號並追加 16～25。兩個新參數皆省略時沿用舊分類。網頁讀取前兩版設定保留原生態，重新生成才套用新版。原 Unity 參數資產與生態表未修改。
- 核心與 Web Release 編譯通過，0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 145 項通過、0 失敗、0 略過，見 `Logs/WorldLab-vegetation-results.xml` 與 `Logs/WorldLab-vegetation-tests.log`。Chrome 實測生態凸顯、參數調整、320 至 1,440 px 版面、設定檔存讀與無效檔案保護。未操作 Unity 介面或完整打包。

### 2026-12-29　河流沉積、沖積平原、河口與三角洲

- [WorldSediment](../Assets/WorldCore/WorldSediment.cs) 以侵蝕量與逕流估算供砂，依流量和坡度向下游輸送，於低平河岸與淺海堆積。地面抬升後重算排水、氣候、河湖、流域與生態。湖泊和窪地截留只計入收支。模型只做一次搬運，尚未模擬分汊、潮汐、波浪與長期演變。
- [沉積圖層](../WorldLab/README.md#河流沉積沖積平原與三角洲) 位於「生成機制分析」，可查看堆積厚度、三角洲原水深、可見入海口和入湖口。側欄「河湖」可調整泥沙供應比例、查看面積及展開泥沙收支。標準種子 2124、供砂 60% 有沖積平原 62,979 km²、三角洲新生陸地 8,408 km²、86 個入海口與 148 個入湖口。
- 核心與 API 用 `sediment: true` 或 `&sediment=true` 啟用。網頁預設開啟，設定檔版本更新為 `worldlab-sediment-v1`。讀取 `worldlab-ecology-v1` 時補入 0% 供砂，重現舊地形。下方較早的流域與河道數據均以無沉積的版本量測。
- 核心與 Web Release 編譯通過，0 警告、0 錯誤。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 143 項通過、0 失敗、0 略過，見 `Logs/WorldLab-sediment-results.xml` 與 `Logs/WorldLab-sediment-tests.log`。JavaScript 語法檢查通過。Chrome 實測圖層、河口讀值、泥沙收支、縮放、窄螢幕、新舊設定檔和供砂調整。未操作 Unity 介面或完整打包。

### 2026-12-28　流域與主要河系

- [WorldWatersheds](../Assets/WorldCore/WorldWatersheds.cs) 以年度水量結算後的下游順序辨識入海口與內流終點。用可見河段公里數決定主支流，另計算 Strahler 河階。設定 `watersheds: true` 或 `&watersheds=true` 取得分析結果。河源和長度會隨顯示門檻變動，湖面排水路徑只表示連通關係。
- [流域圖層](../WorldLab/README.md#流域與河系) 只標示及開放選取有可見河道的流域，其他陸地使用連續灰色地形。Chrome 實測標準種子 2124 顯示 94 個主要流域。等效集水門檻改為 8,000 km²、最短源頭支流改為 160 km 時顯示 13 個，水氣供應量為零時顯示 0 個。
- 點彩色區域查看完整流域，從「水系」或「流域」點河道追蹤上游集水區及下游路徑。桌面在「河湖」顯示統計，窄螢幕在地圖下方。標準種子 2124，東北大陸北岸一條主河長 525.0 km、流域 113,457 km²、年均入海流量 111.7 m³/s。另實測一條流入內流湖的主河，流域 44,980 km²。
- 核心與 Web Release 編譯、JavaScript 語法檢查通過。Unity 6000.0.76f1 的 `WorldGenerationRegressionTests` EditMode 141 項通過、0 失敗、0 略過，見 `Logs/WorldLab-watersheds-results.xml` 與 `Logs/WorldLab-watersheds-tests.log`。Chrome 實測主支流、內流湖、清除、平移縮放、觸控、PNG 預覽、設定檔存讀、零水氣和極端長寬比。新舊服務的標準設定原始 API 回應逐位元組一致。未操作 Unity 介面或完整打包。

### 2026-12-28　繪境世界預設

- 設定區頂端的「建立世界」整合[世界預設](../WorldLab/README.md#世界預設)、種子、隨機生成及全部重設。預設收合，摘要顯示編輯中的預設與種子。四張縮圖取自種子 2124 的自然地形。亮框依目前欄位判定，忽略種子，沒有相符預設時標示「自訂」。隨機生成立即套用，選擇預設或全部重設後按「重新生成」套用。
- Chrome 實測 320～1,366 px 共九種寬度，檢查展開與收合、無效種子自動展開、隨機生成、全部重設、預設切換、海岸比較及設定檔存讀。JavaScript 語法檢查通過。Unity 6000.0.76f1 EditMode 回歸 139 項通過，0 失敗、0 略過，見 `Logs/WorldLab-setup-results.xml`。未完整打包。

### 2026-12-28　繪境世界設定檔

- [世界設定檔](../WorldLab/README.md#世界設定檔) 可下載目前地圖的生成設定、讀回並重新生成。生成器版本或取樣尺寸不符時拒絕替換。完整世界快照仍待開發。
- Chrome 實測種子 −12、群島預設、海岸細化前，另修改種子但未套用。下載後重設並重新生成，再讀回，36 個欄位和 1,153 × 769 樣點的完整 API 回應雜湊一致。損壞 JSON、版本不符、缺欄位、滑桿步距不符及取樣尺寸錯誤均保留原圖與編輯值。三組預設均可生成，另檢查 320 px 頁首與對話框寬度。
- Web Release 啟動與 JavaScript 語法檢查通過。Unity 6000.0.76f1 的 WorldGenerationRegressionTests EditMode 139 項通過、0 失敗、0 略過，見 `Logs/WorldLab-settings-results.xml`。本次修改網頁與文件，未手動操作 Unity 或完整打包。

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
