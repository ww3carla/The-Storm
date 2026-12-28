using UnityEngine;

namespace Furtuna.World
{
    /// <summary>
    /// Harta lumii "Furtuna": pozitiile locurilor importante, in metri, pe terenul de 300 x 300 m.
    /// X = est, Z = nord. Folosita de generatorul de teren si, mai tarziu, de vegetatie si gameplay.
    /// </summary>
    public static class WorldLayout
    {
        public const float Size = 300f;
        public const float MaxHeight = 80f;

        // Lacul Negru (est)
        public static readonly Vector2 LakeCenter = new Vector2(218f, 150f);
        public static readonly Vector2 LakeRadius = new Vector2(36f, 28f);
        public const float WaterLevel = 9f;
        public const float LakeBed = 5f;

        // Locuri
        public static readonly Vector2 Start = new Vector2(150f, 18f);
        public static readonly Vector2 Bridge = new Vector2(108f, 98f);
        public static readonly Vector2 Crossroads = new Vector2(150f, 150f);
        public static readonly Vector2 Clearing = new Vector2(85f, 222f);   // poiana ielelor
        public const float ClearingRadius = 20f;
        public static readonly Vector2 Cabin = new Vector2(152f, 262f);
        public const float CabinHill = 5f;
        public static readonly Vector2 WitchHut = new Vector2(236f, 196f);
        public static readonly Vector2 RitualCircle = new Vector2(190f, 172f);
        public static readonly Vector2 ForesterCabin = new Vector2(112f, 58f);   // cabana padurarului Vasile
        public static readonly Vector2 Ruins = new Vector2(60f, 150f);           // ruinele cetatii (cheia cabanei)
        public const float RuinsRadius = 22f;
        public static readonly Vector2 FisherSpot = new Vector2(181f, 157f);     // Mos Toma, la inceputul pontonului

        // Cararile (polilinii)
        public static readonly Vector2[] MainPath =
        {
            Start, new Vector2(142f, 50f), new Vector2(120f, 80f), Bridge,
            new Vector2(122f, 125f), Crossroads, new Vector2(136f, 184f),
            new Vector2(104f, 210f), Clearing, new Vector2(112f, 244f),
            new Vector2(116f, 262f), new Vector2(124f, 276f), new Vector2(138f, 279f), new Vector2(145f, 271f), new Vector2(144f, 263f), Cabin
        };

        /// <summary>Cararea care urca serpuit din poiana pe dealul cabanei (taiata in teren cu panta constanta).</summary>
        public static readonly Vector2[] CabinTrail =
        {
            new Vector2(112f, 244f), new Vector2(116f, 262f), new Vector2(124f, 276f),
            new Vector2(138f, 279f), new Vector2(145f, 271f), new Vector2(144f, 263f)
        };

        public static readonly Vector2[] LakePath =
        {
            Crossroads, new Vector2(166f, 152f), new Vector2(180f, 156f)
        };

        public static readonly Vector2[] RuinsPath =
        {
            new Vector2(122f, 125f), new Vector2(95f, 140f), new Vector2(72f, 148f), Ruins
        };

        public static readonly Vector2[] ForesterPath =
        {
            new Vector2(128f, 66f), new Vector2(118f, 62f), ForesterCabin
        };

        public static readonly Vector2[] HutPath =
        {
            new Vector2(180f, 156f), RitualCircle, new Vector2(214f, 186f), WitchHut
        };

        // Paraul: coboara din muntii de vest si se varsa in lac
        public static readonly Vector2[] Stream =
        {
            new Vector2(0f, 72f), new Vector2(45f, 84f), new Vector2(80f, 92f), Bridge,
            new Vector2(140f, 112f), new Vector2(170f, 128f), new Vector2(186f, 140f)
        };
        public const float StreamWidth = 4f;
        public const float StreamDepth = 2.2f;

        /// <summary>Distanta de la un punct la o polilinie.</summary>
        public static float DistanceToPolyline(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        /// <summary>Distanta pana la polilinie si pozitia (in metri de la inceput) a celui mai apropiat punct.</summary>
        public static float ClosestOnPolyline(Vector2 p, Vector2[] line, out float arcLength)
        {
            float best = float.MaxValue, run = 0f;
            arcLength = 0f;
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 ab = b - a;
                float len = ab.magnitude;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) { best = d; arcLength = run + t * len; }
                run += len;
            }
            return best;
        }

        public static float PolylineLength(Vector2[] line)
        {
            float len = 0f;
            for (int i = 0; i < line.Length - 1; i++) len += Vector2.Distance(line[i], line[i + 1]);
            return len;
        }

        public static Vector2 PointAlongPolyline(Vector2[] line, float arcLength)
        {
            for (int i = 0; i < line.Length - 1; i++)
            {
                float len = Vector2.Distance(line[i], line[i + 1]);
                if (arcLength <= len) return Vector2.Lerp(line[i], line[i + 1], arcLength / len);
                arcLength -= len;
            }
            return line[line.Length - 1];
        }

        /// <summary>0 in centrul lacului, 1 pe mal, mai mare in afara.</summary>
        public static float LakeFactor(Vector2 p)
        {
            Vector2 d = p - LakeCenter;
            float f = Mathf.Sqrt((d.x * d.x) / (LakeRadius.x * LakeRadius.x) + (d.y * d.y) / (LakeRadius.y * LakeRadius.y));
            // Mal neregulat: golfuri si promontorii
            float a = Mathf.Atan2(d.y, d.x);
            float shore = Mathf.PerlinNoise(Mathf.Cos(a) * 1.4f + 20f, Mathf.Sin(a) * 1.4f + 20f) - 0.5f;
            shore += (Mathf.PerlinNoise(Mathf.Cos(a) * 4f + 50f, Mathf.Sin(a) * 4f + 50f) - 0.5f) * 0.35f;
            return f * (1f + shore * 0.45f);
        }

        public static float DistanceToAnyPath(Vector2 p)
        {
            float d = Mathf.Min(DistanceToPolyline(p, MainPath),
                   Mathf.Min(DistanceToPolyline(p, LakePath), DistanceToPolyline(p, HutPath)));
            d = Mathf.Min(d, DistanceToPolyline(p, RuinsPath));
            return Mathf.Min(d, DistanceToPolyline(p, ForesterPath));
        }
    }
}
