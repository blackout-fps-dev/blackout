using UnityEngine;

// حطه على الـ Prefab الأب لكل سلاح
public class WeaponGrip : MonoBehaviour
{
    [Tooltip("مكان ودوران الإيد اليمين")]
    public Transform gripRight;

    [Tooltip("مكان ودوران الإيد الشمال (سيبها فاضية لو السلاح بإيد واحدة)")]
    public Transform gripLeft;

    [Tooltip("0 = بندقية، 1 = مسدس، 2 = سكينة")]
    public int gripPose;
}
