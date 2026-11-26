using System;
using UnityEngine;

namespace PriorityVolumes
{
    // Capture quarter turns as exact signed axis permutations. This avoids tiny
    // quaternion residuals opening cracks between otherwise touching boxes.
    public static class CoopOrthogonalTransform
    {
        const float Tolerance = .00001f;

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        static void CheckLocal(Transform t)
        {
            var s = t.localScale;
            if (!Finite(t.localPosition) || !Finite(s) || s.x <= 0 || s.y <= 0 || s.z <= 0)
                throw new InvalidOperationException(t.name + ": position must be finite and every parent/local Scale must be positive.");
        }

        public static Matrix4x4 Capture(Transform t)
        {
            CheckLocal(t);
            var rotation = Matrix4x4.Rotate(t.localRotation);
            for (int col = 0; col < 3; col++)
            {
                float sum = 0;
                for (int row = 0; row < 3; row++)
                {
                    float value = rotation[row, col], snapped = Mathf.Round(value);
                    if (!Finite(value) || Mathf.Abs(value - snapped) > Tolerance)
                        throw new InvalidOperationException(t.name + ": clipping supports only 90-degree axis rotations, including parents.");
                    rotation[row, col] = snapped;
                    sum += Mathf.Abs(snapped);
                }
                if (sum != 1)
                    throw new InvalidOperationException(t.name + ": invalid axis rotation.");
            }
            if (rotation.determinant != 1)
                throw new InvalidOperationException(t.name + ": invalid axis rotation.");
            var local = Matrix4x4.Translate(t.localPosition) * rotation * Matrix4x4.Scale(t.localScale);
            return t.parent ? Capture(t.parent) * local : local;
        }

        public static Vector3 Size(Matrix4x4 matrix, Vector3 size)
        {
            if (!Finite(size) || size.x <= 0 || size.y <= 0 || size.z <= 0)
                throw new InvalidOperationException("Box size must be finite and positive.");
            var x = matrix.MultiplyVector(Vector3.right * size.x);
            var y = matrix.MultiplyVector(Vector3.up * size.y);
            var z = matrix.MultiplyVector(Vector3.forward * size.z);
            var result = Abs(x) + Abs(y) + Abs(z);
            if (!Finite(result) || result.x <= 0 || result.y <= 0 || result.z <= 0)
                throw new InvalidOperationException("Transformed box size must be finite and positive.");
            return result;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // SolidRole is authored in the owning block's axes, not the child's axes.
        public static int Face(Matrix4x4 block, SolidRole role)
        {
            int face = (int)role;
            if (face == -1)
                return -1;
            if (face < 0 || face > 5)
                throw new InvalidOperationException("Unknown SolidRole.");
            var direction = Vector3.zero;
            direction[face / 2] = face % 2 == 0 ? -1 : 1;
            direction = block.MultiplyVector(direction);
            int axis = Mathf.Abs(direction.x) > 0 ? 0 : Mathf.Abs(direction.y) > 0 ? 1 : 2;
            return axis * 2 + (direction[axis] > 0 ? 1 : 0);
        }

        // Attached prefabs retain their own rotation. Reject shear that cannot be
        // reconstructed from the position/rotation/scale sent to the other player.
        public static void CheckAttachment(Transform t)
        {
            for (var p = t; p; p = p.parent)
                CheckLocal(p);
            var actual = t.localToWorldMatrix;
            var reconstructed = Matrix4x4.TRS(t.position, t.rotation, t.lossyScale);
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 a = actual.GetColumn(axis), b = reconstructed.GetColumn(axis);
                if (!Finite(a) || !Finite(b) || (a - b).magnitude > Mathf.Max(a.magnitude, .0001f) * .0001f)
                    throw new InvalidOperationException(t.name + ": attached Prefab has shear. Use 90-degree rotations under non-uniform Scale.");
            }
        }
    }
}
