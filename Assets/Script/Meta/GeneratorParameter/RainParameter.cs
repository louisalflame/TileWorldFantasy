using UnityEngine;

[CreateAssetMenu(menuName = "World/ParamRain", order = 15)]
public class RainParameter : ScriptableObject
{
    [Min(1f), Tooltip("形成河道所需的最小上游集水格數。越大，細小支流越少。每個陸地格提供一單位降水。")]
    public float MIN_CATCHMENT = 8f;
    [Min(0f), Tooltip("源頭支流併入更長主流前的最短長度（格，斜向計實際距離）。主流連續量到出口；太短的支流整段移除，真實集水量仍保留。設為 0 關閉，建議先試 8～16。")]
    public float MIN_HEADWATER_LENGTH = 8f;
    [Range(0f, 1f), Tooltip("坡度接近時優先匯入已有水流的程度，減少規則山坡上成排平行小河。0 為單純最陡排水，越大越容易合流；不跨越山脊或產生循環。")]
    public float FLOW_CONVERGENCE = 0.6f;
    [Min(0.01f), Tooltip("最小集水量的河道寬度（格）。寬度隨集水量平方根增加。")]
    public float WIDTH_SCALE = 0.6f;
    [Min(1f), Tooltip("河道最大寬度（格）。河流預覽與存檔值為實際寬度除以此值，範圍 0～1。")]
    public float MAX_WIDTH = 8f;
    [Min(0f), Tooltip("坡度對河寬的縮減強度。越大，陡峭山溪越細；平原匯流後較寬。")]
    public float SLOPE_NARROWING = 40f;
}
