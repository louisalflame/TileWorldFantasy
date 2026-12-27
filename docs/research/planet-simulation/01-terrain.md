# 地形｜山脈從哪裡開始，海岸在哪裡結束

[研究索引](README.md) · [下一篇　氣溫與濕度](02-climate.md) · 研究對象 [星球推演 · 世界生成器](https://github.com/yuuranku/planet-simulation)（21b44b5）

最值得拆出來學的是三個彼此獨立的決定。**哪裡是大陸、哪裡受構造影響、哪些海岸容易破碎**。只調一組雜訊，很難在加強沿岸山脈時仍保有大片平原與平滑沙岸。

## 對方如何從球面生成地形

以下以程序生成、第二版地形為主。匯入高度圖、手繪輪廓與舊世界有不同分支。

### 1. 用兩張底圖分開決定板塊與地殼

- **板塊歸屬**。在球面挑相隔一定距離的中心，給各中心不同影響範圍。查詢位置先受低頻雜訊扭曲，再比較加權距離。這是類似 Voronoi 的分區，扭曲可打破筆直邊界。粗格寬度上限 544，高為寬的一半。大尺度的計算成本因此有上限。
- **地殼性質**。另外放置大陸核心，依聚集程度合成大陸群，讓不同群之間有機會留出海峽。另處理極區、附屬陸塊、沿岸群島與外海島弧。最後按面積校正陸殼分布。板塊可以同時包含海床與陸地，大陸內部也可以有板塊交界。
- **為何校正兩次**。先讓陸殼面積接近想要的陸地面積，後面才用海平面選出實際露出的部分。若陸殼太少，只降海平面硬湊面積，可能把陸坡大面積露出，原有平原也一起變成高地。

[尺度與版本](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/03-body.ts#L1-L11) · [板塊分區](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/04-body.ts#L3-L50) · [大陸與島鏈](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/05-body.ts#L57-L187) · [面積校正與輪廓輸入](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/05-body.ts#L185-L224)

### 2. 從邊界兩側的關係取得山系走向

找出異板塊相鄰的邊界，將兩側相對速度分解成朝向對方與沿邊滑動的分量。對每個板塊內部傳播鄰近邊界的資訊，再用離邊界的距離控制隆起或下沉。這是一次性地形估計，無須逐年移動板塊。

| 條件 | 地貌上的效果 | 值得保留的空間關係 |
| --- | --- | --- |
| 兩側陸殼聚合 | 寬廣隆起和山地 | 峰線旁能有大片高原 |
| 海陸聚合 | 陸側山帶、海側深槽 | 峰線和槽底在邊界兩側，位置錯開 |
| 兩側洋殼聚合 | 一側隆起，另一側下沉 | 島弧旁有較深海域。哪側隆起帶有人為選擇 |
| 分離 | 陸上裂谷或海底高脊 | 同一種運動在陸地與海床有不同結果 |
| 以剪切為主 | 邊界附近較局部的起伏 | 不會每條縫都變成連續高牆 |

先按地殼連續值形成洋底、陸坡、陸架與陸地的基準高度，再在細格上分別取樣基準面與構造起伏。取樣座標受擾動以減少格網痕跡。強烈抬升區才加強稜線，較平緩的內陸另有丘陵分區。這能拆開「山系位置」和「山峰粗糙度」兩項控制。

[相對速度與邊界傳播](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/06-body.ts#L4-L94) · [兩側高程響應](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/06-body.ts#L95-L132) · [基準高度](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/07-body.ts#L1-L29) · [全解析度合成](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/08-body.ts#L1-L70)

### 3. 按尺度安排島嶼、侵蝕與海拔校準

1. 將高度做成直方圖。球面經緯格在高緯度代表的面積較小，依緯度加權，再找達到目標陸地比例的高度切點。手繪輪廓另有約束。
2. 新版在海平面初定後補小島。島形受長軸、分葉、局部扭曲與成因影響，島外逐漸過渡到海床。避免小島在粗格取樣時消失，也避免所有小島同樣圓、同樣高。
3. 水滴在連續座標沿坡移動，方向有慣性。坡降、速度與剩餘水量影響能攜帶的泥沙，攜沙不足時從附近取土，過量或遇上坡時沉積。入海有沉積上限，鎖定區受保護。這一步改變地形，發生在氣候與正式河網求解之前，水滴軌跡不能拿來當最終河道。
4. 侵蝕後再校正海面或恢復輪廓。依設定把陸地高度分位映到目標高程分布，可保留大致高低次序，也會改變局部坡度。後續還有碎島、海岸與湖盆處理，不能承諾最終陸地比例精確等於輸入。

[海面估計](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/09-body.ts#L1-L35) · [島嶼形狀](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/14-body.ts#L2-L78) · [水滴行為](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/14-body.ts#L129-L231) · [Rust 侵蝕核心](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/terrain-analysis/src/erode.rs) · [侵蝕後校正](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/10-body.ts#L1-L73)

### 4. 讓海岸有不同成因，讓湖泊有來源

大陸近岸有一個緩慢變化的區域值，控制細節增加的程度。再針對淺海與低岸做局部修形。高緯山地海岸能沿入海谷地下切出峽灣，中緯丘陵則可形成被海淹入的谷口。近岸水深也受相鄰陸高限制，使插值出的海岸和等高線較吻合。比一格小的沙壩沒有直接堆成一排陸格。

普通程序路徑以四鄰接找海平面下的水域，保留主海洋及夠大的內海，消除極小水窪，讓其餘封閉水域保有盆底起伏並記成湖盆候選。**地形只提供能裝水的形狀，水文再決定能留住多少水**。水文入口還有一次八鄰接的小水域清理，兩階段使用的連通定義有差別，尤其要檢查只有角相接的水面。

手繪輪廓走另一條路。固定兩側岸格、往同側傳播坡度，限制侵蝕跨越指定海岸，最後依原生乾岸安置指定湖區。這是保留作者意圖的案例。

[海岸塑形](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/11-body.ts#L30-L135) · [湖盆候選](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/12-body.ts#L1-L61) · [水文前處理](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/03-body.ts#L16-L48) · [輪廓約束](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/planet/14-body.ts#L289-L374)

## TileWorldFantasy 可以怎麼獨立試驗

[現有地形生成](../../../Assets/Script/Meta/Generator/TerrainGenerator.cs) 已有大陸、山區、山稜、細節四層。現有海岸過渡主要約束世界四邊，與每塊大陸各自的海岸是兩種距離。下面各項可單獨試，並未決定採用。

| 想改善的現象 | 最小對照 | 觀察與代價 |
| --- | --- | --- |
| 每段海岸看起來一樣 | 固定大陸輪廓，從海陸交界算帶正負號的距岸值。只在近岸用另一張低頻圖改變細節強弱 | 分段數轉角、岸長與碎島數。若狹窄地峽斷開，先加鎖定區或縮小影響帶 |
| 山脈像散落的島 | 固定同一張地形，以少量曲線或分區邊界的距離調節既有山區權重，保留山稜和細節 | 看連續高地長度、可穿越缺口、平原占比。若只要長山系，這個試驗不需要完整板塊 |
| 陸地面積難預期 | 先做唯讀統計，分開量固定外海、內部陸地及整圖陸地。之後才評估可選的面積校正 | 若固定帶占 20%，整圖 50% 陸地等於內部 62.5%。實作還需考慮過渡帶和同高平台。保留原 LAND_THRESHOLD 的門檻意義 |
| 想要被群山包圍的湖 | 在地形完成後記錄盆地邊界、最低出口與深度，先只畫候選區 | 分開看低於海平面的內陸水域與高山窪地。單靠海拔正負找不到後者 |

**解析度陷阱**。原地形在對應世界座標必須一致。每次以輸出格重新估分位、按格侵蝕或重建距岸場，都可能破壞這項特性。可以先獨立評估固定世界座標的引導場，或把依格網改動的結果放在原地形之後，分開驗證。固定外海仍須完整保留。矩形地圖四周不環繞，不直接套用球面的緯度權重。

**建議驗證**。同 seed 比較 257×129 和 513×257 的對應取樣點，記錄原高度最大差、外海被改動格數、後處理造成的海陸翻轉格數。另做一組所有高度相同的地圖，檢查分位控制有無硬切成直線。三項分開報告，避免只看最終縮圖。

[地形測試](../../../Assets/Tests/Editor/WorldGenerationRegressionTests.cs#L204-L318) · [覆蓋對高度的調整](../../../Assets/Script/Meta/Generator/ClimateCoverage.cs#L41-L67) · [湖泊與河網](04-rivers.md)
