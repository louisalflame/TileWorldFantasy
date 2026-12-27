# 河流｜水往哪裡去，哪些河道值得畫

[研究索引](README.md) · [生態](03-biomes.md) · 研究對象 [星球推演 · 世界生成器](https://github.com/yuuranku/planet-simulation)（21b44b5）

最有用的區分是**地形提供出口，氣候提供來水，河網累積流量，製圖決定可見程度**。地圖上刪掉一條雜亂細線，理論上不該讓下游少一條支流的水。兩個專案都已把顯示篩選與流量累積分開。

## 對方如何解開「先有湖，還是先有河」的問題

### 1. 用臨時排水樹估湖，再求正式流向

先辨認海洋、既有湖泊和地形階段留下的湖盆候選。普通程序地形在複製前還會清理殘留的小片低於海面的水域。接著在工作副本上由已知出口往內做優先洪泛（Priority Flood）。低窪格會得到排出所需的最低水面，以及往回通到出口的父格。

用這棵臨時樹從內向外累加各格年逕流乘面積，估算每個窪地可能收到多少水。這能打破相互依賴，代價是湖泊初估採用的集水路徑與最後河道可能有差異。

| 盆地條件 | 對方怎麼近似 | 對地圖的意義 |
| --- | --- | --- |
| 供水不足以維持滿湖 | 比較流入與湖面淨蒸發，從低處選能維持的水面。極乾區再限縮 | 可成為內流終點，不強求每條河都到海 |
| 供水足且盆地夠深 | 依盆地深寬、原有候選標記和溢流口保留湖面，安排出水路徑 | 上游河道入湖，湖另一側能流出幹流 |
| 淺而寬、潮濕小坑或編輯造成的碎窪 | 可能以排水通道穿過，避免每一處凹陷都變成死水湖 | 與「把所有填高格塗藍」差異很大 |
| 使用者指定湖岸 | 另有岸線、出口與保護限制 | 自動修形需尊重既有水域 |

這是含有面積上限、經驗參數和版本分支的靜態估計。不能據此推斷每個湖都有逐時守恆的水位模型。尤其在淨蒸發接近零時，單用來水除以淨蒸發會失去意義，先由盆地容量和溢流口限制。

[水域前處理](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/03-body.ts#L5-L48) · [洪泛核心](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/terrain-analysis/src/priority_flood.rs#L76-L148) · [初估來水](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/04-body.ts#L1-L36) · [內流、外流與出口](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/04-body.ts#L107-L236)

### 2. 決定每格下游，再累積流量與流域

- **有坡度**。先取八鄰域中單位距離下降最多的方向。緩坡上，相鄰格共享一個平滑變化的方向偏好，只在足夠接近最陡下降的候選間調整。這可減少所有格一起朝同一個網格方向走的現象。
- **平坦面**。從有出口的位置反向傳播帶距離成本的路徑，等高格只能流往出口距離更小的鄰格。湖面另有連通出口規則。這使平面有方向，無須在真實高度上製造微小斜坡。
- **每格供水**。季溫扣除當地海拔影響後，估算雨雪分配、融雪、蒸散需求、土壤蓄水與釋出。以年初和年末土壤含水一致的條件估計起始水量，減少人為選定起始季節的影響。年逕流深度乘上格面積再換算成年平均流率。球面格面積依緯度改變。
- **河網累積**。依每格尚有多少上游未算完建立拓撲序，正向累加年流量與可選的分季流量，反向把出口身分傳回上游。全量的流域歸屬與只顯示面積較大流域的圖層可分開。
- **人工作河例外**。手繪河段有補水、限制流量、截斷等規則，不能把這些例外混進自然河網的守恆驗證。

[流向與平地距離](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/05-body.ts#L22-L129) · [雨雪與蓄水](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L685-L726) · [面積與流域](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/06-body.ts#L2-L35) · [拓撲序與累積](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/01-body.ts#L470-L514) · [手繪例外](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/07-body.ts#L14-L76)

### 3. 讓山坡上的細線退場

這一段與本地曾處理的平行支流問題最相關。對方在完成流量後還有數層篩選。

1. **先估候選門檻**。參考高流量格的排序、陸格總數與固定下限。實作參照約陸格數 3% 的排名。它沒有保證 3% 的陸地都會畫成河。
2. **找谷地**。用附近非海洋格的平均高度減去本格高度，再依全圖的正谷深分布調整尺度。靠近下游谷地的短上游段也能通過。寬闊沖積平原可能幾乎沒有谷深，因此對已匯集大量水的平坦河段及幹流放行。分水平與垂直的滑動加總能避免逐格重掃整個視窗。
3. **再檢查鄰近強河**。把源頭追到匯流點，若一條弱支流的大部分路徑都貼著更大河道，且自己還沒有幹流規模，便隱藏它。這個判定用的是鄰近比例和流量差，沒有嚴格比較兩條線的方向，可能誤傷隔著窄稜的雙谷。
4. **迭代剪短枝**。支流被刪後，原本的交會點可能只剩一個上游，因此重新計算連接關係。手繪河段另行保留。
5. **向下游補連通**。已留下的河道要能到達海、湖或合法終點。特別處理出湖後被前面步驟誤刪的河段。

[流量門檻](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/07-body.ts#L1-L13) · [谷深與平原例外](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/07-body.ts#L77-L163) · [相鄰弱支流、剪枝與閉合](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/07-body.ts#L164-L266)

### 4. 把製圖與水文分開

| 輸出 | 參考做法 | 不宜直接推論 |
| --- | --- | --- |
| 河段中心線 | 匯流點切段，找海岸或湖岸交點，保護端點後平滑，在谷底範圍內加入彎曲 | 彎曲後經過的每一格都有新的物理流向 |
| 縮放層級 | 沿最長上游辨認主幹，以地圖尺度決定顯示層級 | 縮小時隱藏的河流沒有水 |
| 三角洲、濕地、小湖 | 低平河口生成面狀沉積區，依地勢與水源找濕地，另有小於一格的湖泊符號 | 每個三角洲都有可分流的水網，每個裝飾湖都有獨立集水區 |
| 顯示高度 | 在顯示副本對齊湖面、出口切谷與填平地帶，湖岸以相對湖面高度求交線 | 顯示上的切谷必然改變原地形或通行成本 |

[切段與岸線](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/08-body.ts#L1-L107) · [縮放與主幹](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/09-body.ts#L1-L85) · [河曲與三角洲](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/10-body.ts#L70-L157) · [濕地](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/11-body.ts#L1-L79) · [小湖](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/12-body.ts#L1-L74) · [顯示地表](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/13-body.ts#L1-L94) · [湖岸](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/hydro/14-body.ts#L1-L15)

## 對照本地的三個獨立試驗

[RiverGenerator](../../../Assets/Script/Meta/Generator/RiverGenerator.cs) 已有填高排水面、平地父格、上游累積、坡度相近時向已有水流靠攏、最長主幹與短枝剪除。現有平行河改善主要發生在**選路階段**。對方另在**顯示階段**隱藏靠得太近的弱支流。兩者可以分開測。

### A. 先問降雨如何改變流量

一份 512×512、seed 2124 存檔中，陸地熱帶雨林有 1,698 / 11,363 格帶河道（14.94%），熱帶沙漠有 1,565 / 11,338 格（13.80%）。判準為高於快照海平面且 TileUnit.River 大於零，含擴寬後的格。它衡量覆蓋面積，無法代表源頭數或實際流量。沙漠可以有發源於遠方的幹流。

目前每陸格供水一單位，累積水量同時參與下游選路和河寬。**若直接改降雨，連流域邊界都有可能改變**。可先固定既有 Receiver，只改每格供水並重算流量。第二次才允許水量影響選路。兩次差異就能分辨是哪個因素造成。

- 另存上游格數和加權流量。保留 MIN_CATCHMENT 的格數意義，並明確決定流量是否另設顯示門檻。河寬若用新單位也要另定參考流量。
- 以兩條等面積支谷作手算。各有十格，濕谷每格供二單位、乾谷每格供半單位，交會格再供一單位。無損失時交會格應為 26，隱藏乾支流後仍為 26。整張圖供水均設一時應能還原原本的流量。
- 守恆檢查只加各終點收到的量，勿把每段累積值相加。先排除人為截流與湖面損失。後續若加入蒸發或取水，要把損失列入收支。

### B. 只改善平行線

先固定 Receiver 與 Discharge，從 VisibleChannel 的副本做鄰近弱支流篩選。用單斜面、兩條隔稜平行谷、平坦大河、兩支流剛要交會四個小圖對照。記錄平行相鄰段長度、誤刪獨立支谷數、可見幹流斷點、原水量最大差。只做顯示時，後兩者應為零。寬河擴張後的像素可能黏成一條，測試以中心線為準。

### C. 只辨認湖盆

用填高面與原高程的差取得候選深度，依相同溢出口和連通性分組。先顯示盆底、溢流口和不同水位的淹沒面積，不改地形。另以相同盆地施加乾濕兩組來水，檢查內流與溢流選擇。相鄰盆地、只有角相接的兩汪水與一個有兩個等高出口的盆地，都值得獨立測。最低出口要可重現，湖水不能循環回到自己。

**資料限制**。目前 [TileUnit](../../../Assets/Script/Meta/TileUnit.cs) 的 River 是正規化後的河寬覆蓋值。光靠存檔無法精確還原中心線、下游、流量或集水區。A、B、C 都需要在生成時讀取排水中間資料，不能把舊圖的寬河像素當成許多平行支流。

[排水與守恆測試](../../../Assets/Tests/Editor/WorldGenerationRegressionTests.cs#L414-L516) · [平行線與剪枝測試](../../../Assets/Tests/Editor/WorldGenerationRegressionTests.cs#L1129-L1192)
