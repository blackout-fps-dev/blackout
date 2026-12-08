using System.Collections.Generic;

// THE DISTRICT PLAN - the layout of the Egyptian neighbourhood as data.
//
// This file holds no Unity types on purpose. DistrictMap reads it to build the playable street, and
// the preview renderer reads the same rows, so a plan drawing and the street in the game cannot drift
// apart. Adding an interior to a block that is a shell today is the interior flag in its row: the
// street does not move, and nothing is rebuilt.
//
// The place is invented. It is laid out after the feel of the Borg El Arab airport road corridor in
// Alexandria: a wide dual carriageway with a planted median, sand at the edges, low concrete and red
// brick blocks with a shop at street level, workshops in a yard, palms, and lamps down both kerbs.
// Nothing here is traced from a real map, and there is no airport in this pass.
public static class DistrictPlan
{
    // ---------------------------------------------------------------- the road section, in metres
    public const float MinX = -78f, MaxX = 78f;      // the street runs along x
    public const float MedianHalf = 2.2f;            // planted median, kerb to kerb 4.4 m
    public const float CarriageEdge = 9.0f;          // 6.8 m carriageway each way, two lanes
    public const float WalkEdge = 12.4f;             // 3.4 m sidewalk, and the building line
    public const float CrossX0 = 24f, CrossX1 = 38f; // the side street through the block
    public const float GroundH = 4.2f;               // shop floor, taller than the flats above
    public const float FloorH = 3.2f;                // every floor above
    public const float DoorW = 1.8f, DoorH = 2.6f;
    public const float Wall = 0.4f;                  // exterior wall thickness

    // ---------------------------------------------------------------- one row per building
    // id, x0, x1, z0, z1, floors, facade tint, interior (0 shell / 1 walk-in), shop sign
    public struct Block
    {
        public string id;
        public float x0, x1, z0, z1;
        public int floors;
        public string style;
        public int interior;
        public string sign;

        public float Width { get { return x1 - x0; } }
        public float Depth { get { return z1 > z0 ? z1 - z0 : z0 - z1; } }
        public float Height { get { return GroundH + (floors - 1) * FloorH; } }
        public float CX { get { return (x0 + x1) * 0.5f; } }
        public bool South { get { return z0 > 0f; } }         // built on the +z side of the street
        public float Facade { get { return South ? z0 : z1; } }
        public float Inward { get { return South ? 1f : -1f; } }
        public float Back { get { return South ? z1 : z0; } }
    }

    static Block B(string id, float x0, float x1, float z0, float z1, int floors, string style, int interior, string sign)
    {
        return new Block { id = id, x0 = x0, x1 = x1, z0 = z0, z1 = z1, floors = floors, style = style, interior = interior, sign = sign };
    }

    // south side, z 12.4 .. 27.9 (15.5 m deep)
    public static readonly Block[] Blocks = new Block[]
    {
        B("S1", -78f, -52f, 12.4f, 27.9f, 4, "Plaster#D9CDB4", 1, "sign_01"),   // مطعم الأسطورة  walk-in restaurant
        B("S2", -50f, -30f, 12.4f, 27.9f, 5, "Plaster#D8B47A", 0, "sign_02"),   // بقالة النور
        B("S3", -26f, -4f, 12.4f, 27.9f, 3, "Brick#8A4B39", 1, "sign_06"),      // ورشة نجارة     walk-in workshop
        B("S4", -2f, 24f, 12.4f, 27.9f, 6, "Concrete#9C9A94", 0, "sign_09"),    // حلاق الأمانة
        B("S5", 38f, 58f, 12.4f, 27.9f, 4, "Plaster#E8E4DA", 0, "sign_05"),     // مخبز أبو خالد
        B("S6", 60f, 78f, 12.4f, 27.9f, 5, "Plaster#D8B47A", 0, "sign_04"),     // كافيه النيل

        // north side, z -27.9 .. -12.4
        B("N1", -78f, -56f, -27.9f, -12.4f, 5, "Plaster#D8B47A", 0, "sign_03"), // صيدلية الشفاء
        B("N2", -54f, -34f, -27.9f, -12.4f, 4, "Plaster#D9CDB4", 1, "sign_07"), // كشري التحرير   walk-in koshary
        B("N3", -32f, -10f, -27.9f, -12.4f, 6, "Concrete#9C9A94", 0, "sign_08"),// جزار الحاج سيد
        B("N4", -8f, 14f, -27.9f, -12.4f, 3, "Brick#8A4B39", 0, "sign_06"),     // ورشة نجارة
        B("N5", 38f, 62f, -27.9f, -12.4f, 5, "Plaster#E8E4DA", 0, "sign_10"),   // عصير القصب
        B("N6", 64f, 78f, -27.9f, -12.4f, 4, "Plaster#D9CDB4", 0, "sign_04"),   // كافيه النيل
    };

    // the sand yard on the north side, between the last workshop and the side street
    public const float YardX0 = 14f, YardX1 = 24f;

    // the narrow service alley between S2 and S3
    public const float AlleyX0 = -30f, AlleyX1 = -26f;

    // the crossing points in the median, so the two halves of the street are joined on foot
    public static readonly float[] Crossings = new float[] { -40f, 0f, 60f };

    public static int Enterable()
    {
        int n = 0;
        for (int i = 0; i < Blocks.Length; i++) if (Blocks[i].interior == 1) n++;
        return n;
    }
}
