using System.Collections.Generic;
using UnityEngine;

namespace Munchkin.Presentation.Tabletop
{
    /// <summary>
    /// Exact 24-element proper cube symmetry group (octahedral rotation group O) mapping
    /// any baked trajectory's natural top face (1..6) onto the server-authoritative die face (1..6).
    /// Face convention matches Resources/Dice/MunchkinDie3D.obj after Unity OBJ (-X, Y, Z) import:
    /// 1 = +Y, 6 = -Y, 2 = +Z, 5 = -Z, 3 = +X, 4 = -X (opposite faces sum to 7).
    /// </summary>
    public static class DiceCubeSymmetry
    {
        public static readonly Quaternion[] GroupRotations = BuildOctahedralGroup();

        public static Vector3 GetFaceNormal(int face) => Mathf.Clamp(face, 1, 6) switch
        {
            1 => Vector3.up,
            6 => Vector3.down,
            2 => Vector3.forward,
            5 => Vector3.back,
            3 => Vector3.right,
            4 => Vector3.left,
            _ => Vector3.up
        };

        public static Quaternion RotationBringingFaceUp(int face)
        {
            Vector3 normal = GetFaceNormal(face);
            for (int i = 0; i < GroupRotations.Length; i++)
            {
                if (Vector3.Dot(GroupRotations[i] * normal, Vector3.up) > 0.999f)
                    return GroupRotations[i];
            }
            return Quaternion.identity;
        }

        public static Quaternion ResolveMeshOffset(int naturalTopFace, int serverResultFace, int yawVariant = 0)
        {
            Vector3 targetLocalNormal = GetFaceNormal(naturalTopFace);
            Vector3 serverNormal = GetFaceNormal(serverResultFace);
            int targetMatch = ((yawVariant % 4) + 4) % 4;
            int found = 0;
            Quaternion fallback = Quaternion.identity;

            for (int i = 0; i < GroupRotations.Length; i++)
            {
                Quaternion q = GroupRotations[i];
                if (Vector3.Dot(q * serverNormal, targetLocalNormal) > 0.999f)
                {
                    fallback = q;
                    if (found == targetMatch)
                        return q;
                    found++;
                }
            }
            return fallback;
        }

        private static Quaternion[] BuildOctahedralGroup()
        {
            Quaternion[] baseOrientations =
            {
                Quaternion.identity,
                Quaternion.Euler(180f, 0f, 0f),
                Quaternion.Euler(90f, 0f, 0f),
                Quaternion.Euler(-90f, 0f, 0f),
                Quaternion.Euler(0f, 0f, 90f),
                Quaternion.Euler(0f, 0f, -90f)
            };

            var list = new List<Quaternion>(24);
            for (int b = 0; b < baseOrientations.Length; b++)
            {
                for (int y = 0; y < 4; y++)
                {
                    Quaternion yaw = Quaternion.Euler(0f, y * 90f, 0f);
                    Quaternion combined = Normalize(yaw * baseOrientations[b]);
                    list.Add(combined);
                }
            }
            return list.ToArray();
        }

        private static Quaternion Normalize(Quaternion q)
        {
            float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (mag <= 1e-6f) return Quaternion.identity;
            return new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag);
        }
    }
}
