# 氣溫與濕度｜從海洋到山脈背面

[研究索引](README.md) · [地形](01-terrain.md) · [下一篇　生態](03-biomes.md) · 研究對象 [星球推演 · 世界生成器](https://github.com/yuuranku/planet-simulation)（21b44b5）

**先釐清濕度是哪一種水。** 沿風輸送的是空氣中的水氣，落地的是降水，根系能用的是土壤可用水，流進河網的是逕流。四者可能在同一格差很多。只靠一張 0～1 分類圖，很難回答「這片沙漠為何有大河」。

本篇只研究生成一張靜態氣候圖所需的計算。對方取四種代表性季節條件，用以估計年平均、極值和水熱是否同時出現。計算這些樣本不需要讓玩家世界經過四季。

## 對方的氣候計算

### 1. 把海陸形狀轉成氣候能使用的資訊

從完整高程降採樣出粗格的地形高度與陸地比例。以過半或剛好一半陸地作為陸格，另保留連續的陸地比例。對已知的手繪或匯入湖泊，另記水面覆蓋。自然水文稍後才定下來的新湖，不會在這一輪自動回頭改寫大氣。

| 中間資料 | 它回答的問題 | 少了它會混淆的情形 |
| --- | --- | --- |
| 到海、到陸的兩張距離圖 | 水面離多遠、海岸朝哪裡 | 同樣靠海，可能是向海吹風或從海吹來 |
| 周圍大片區域的陸地比例 | 當地受大陸還是海洋調節 | 小島和大陸邊緣都只距海一格 |
| 沿風向回溯的海面長度與山脊 | 水氣從哪裡來，途中遇過多高的屏障 | 同距海的山口與封閉盆地 |
| 多方向的開放海面供應 | 季均風場漏掉哪些過境天氣 | 平均風向不代表所有能帶雨的方向 |

[粗格與已知湖面](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/03-body.ts#L104-L129) · [海面暴露與山脊](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L321-L370) · [沿風回溯](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L412-L441) · [多方向取樣](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L625-L647)

### 2. 先求海平面參考溫度，細格再扣高程

緯度決定日照背景，傾角、輻射與世界溫度偏移改變基準。對方以類地緯度氣溫資料起步，疊加經驗校正。陸地對日照改變的反應較快，海水保留較多上一季影響。大陸深處與岸邊因此有不同的冷暖振幅。這套設計偏向類地世界，不能由此推定極端星球也準確。

海洋先按風帶、海盆寬度與海岸形狀推估環流。將描述流線的純量場平滑後再求方向，減少相鄰流向互相衝突。熱量在相鄰海格間傳遞，陸地阻斷這個過程。沿岸的偏暖或偏冷再往內陸衰減，連帶影響蒸發。

粗格結果放回細格後，陸地每升高約 1,000 公尺，在當地參考氣溫上扣約 6.5°C。如此可讓細小高峰仍有低溫。反過來，若粗格已抹掉山脊，補回峰頂低溫也補不回該山脈的雨影。水文接收的是未扣高程的季溫，會自行做同一修正，移植概念時要避免重複降溫。

[日照與基準](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/03-body.ts#L133-L152) · [洋流與熱輸送](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L178-L289) · [海陸溫度](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L269-L318) · [細格溫度](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/03-body.ts#L420-L453) · [水文讀取溫度](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/01-body.ts#L685-L699)

### 3. 由溫差與氣壓組出風場

對方用緯度風帶提供大方向，再讓地表溫差影響氣壓，以氣壓梯度、緯度相關偏轉及海陸風修正。熱帶暖空氣聚集上升的位置會隨經度改變，經平滑後影響主要雨帶，往高緯逐漸減弱。溫度先影響風，風再決定水氣路徑。因此雨林與乾燥帶可以隨大陸輪廓偏移。

可拆開使用的想法是把「大範圍盛行風」和「局部地形如何處理來風」分開。要驗證山脈是否有作用，一個固定風向就夠了。

[風帶與氣壓梯度](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L404-L489) · [熱帶輻合帶](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L527-L573) · [各階段呼叫](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/03-body.ts#L236-L328)

### 4. 追蹤水氣，分開處理迎風和背風

1. **補給**。海面溫度、洋流冷暖及風速影響水氣來源。海面供應和陸上既有水氣的去留分開計算。
2. **逆風找來源**。每格估計空氣在前一步的位置。位置落在格子間，以周圍四格插值。風在單次求解中固定，來源索引、插值權重與釋水比例可預算，避免每輪重找。
3. **地形作用**。上風到本格正在爬坡時提高釋水比例，下降時削弱背景降雨。只有真正落地的部分離開氣團，重新蒸發的水仍可往後輸送。因此雨影有兩個來源，分別是前面已經下過雨，以及當地處於下沉氣流。
4. **求穩定分布**。兩份緩衝交替讀寫，輕微混合鄰格以減少條紋。參考實作取末輪的降雨通量做後續換算。把所有求解輪次的結果加總，會讓迭代次數直接放大總雨量。
5. **補足粗格缺漏**。再考慮過境天氣、近岸冷暖、季風與經驗校正，轉成季降水量，平滑後清除浮點誤差造成的負值。這個結果不能視為嚴格守恆的大氣模型。

[蒸發與背景雨](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L623-L662) · [輸送與地形效應](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L60-L123) · [Rust 對照](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/terrain-analysis/src/adv.rs#L100-L199) · [降水修正](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/02-body.ts#L708-L805) · [迭代與平滑](https://github.com/yuuranku/planet-simulation/blob/21b44b5bf3947d31920fba52570c97bda94f193c/src/sim/parts/climate/03-body.ts#L328-L355)

## 在現有專案中，兩件容易做錯的事

**單位不相同**。[TemperatureGenerator](../../../Assets/Script/Meta/Generator/TemperatureGenerator.cs) 以緯度與雜訊生成 0～1，[WeatherGenerator](../../../Assets/Script/Meta/Generator/WeatherGenerator.cs) 提供濕度訊號。地形也沒有公尺標定。若只想測效果，先定義海面至最高點的總降溫幅度。若要使用每公里遞減率，須明定哪個海拔對應海平面以上一個高度單位，並清楚區別海平面參考溫度和地表溫度。

**排序會抵銷降溫**。[ClimateCoverage](../../../Assets/Script/Meta/Generator/ClimateCoverage.cs#L65-L91) 在各高度帶內依溫度名次分配固定權重。假設山區整帶都降 0.2，若未截斷、未製造同值且組內順序不變，分類完全相同。依連續高度降溫可改變組內名次，各帶的冷熱配額仍很接近。濕度又在高度和溫度相同的組內重排，同樣會削弱一整組的乾濕偏移。見[實際存檔統計](03-biomes.md)。

另有順序問題。現有覆蓋階段可能移動少數高度，令先前算好的海岸或山口失效。若未來要讓氣候讀地形，可評估先完成獨立的高度配額調整，再固定海陸、求氣候，最後才分溫濕類別。是否改變現行分類政策仍待決定。

## 可獨立驗證的最小設計

先用一幅左右都有海的矩形剖面，中央放南北向山脊，山上留一個低鞍部。固定緯度、海陸、雜訊及各條件的總水氣供應。建議先在獨立記憶體中比較以下結果。

| 改一項 | 比較哪些量 | 若失敗，先查 |
| --- | --- | --- |
| 平原改成山脈，風由西往東 | 等距兩側的平均降雨差、鞍部下風處與完整山脊後方的差 | 是否只按距海給雨、山脊被降採樣抹平 |
| 風向反轉 | 對稱地形的迎風多雨側應交換 | 上風取樣正負號、把球面左右環繞帶入矩形 |
| 同一幅地形放大一倍解析度 | 按世界距離比較雨影長度與內陸降雨剖面 | 固定格數或固定迭代輪數造成水氣走不到內陸 |
| 僅增加高度降溫 | 分開記連續溫度均值、分類後均值、各帶最熱類比例 | 降溫被配額抵銷、重複扣海拔或提早截斷 |

若只用單一方向，可先沿風逐列傳遞剩餘水氣，明確記錄補給、落地與離開邊界的量。多風向和洋流留作分開的對照。降水與逕流使用連續資料，生態表仍可取分類值。這讓水文試驗不必先決定要不要更動配額。
