using System;
using System.Numerics;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.DataStructures.Unity
{
    [DataContract]
    [Serializable]
    public class NitroxTransform
    {
        [DataMember(Order = 1)]
        public NitroxVector3 LocalPosition;

        [DataMember(Order = 2)]
        public NitroxQuaternion LocalRotation;

        [DataMember(Order = 3)]
        public NitroxVector3 LocalScale;

        public Matrix4x4 LocalToWorldMatrix
        {
            get
            {
                Matrix4x4 cachedMatrix = Matrix4x4Extension.Compose(LocalPosition, LocalRotation, LocalScale);

                return Parent != null ? cachedMatrix * Parent.LocalToWorldMatrix : cachedMatrix;
            }
        }

        public NitroxTransform? Parent;

        [IgnoredMember]
        public NitroxVector3 Position
        {
            get
            {
                Matrix4x4 matrix = Parent?.LocalToWorldMatrix ?? Matrix4x4.Identity;
                return matrix.Transform(LocalPosition);
            }
            set
            {
                if (Parent == null)
                {
                    LocalPosition = value;
                    return;
                }
                // A parent without size in some direction cannot be inverted; keep the last position rather than NaN.
                if (!TryGetWorldToParent(out Matrix4x4 worldToParent))
                {
                    return;
                }
                NitroxVector3 localPosition = (NitroxVector3)(Matrix4x4Extension.Compose(value, ToFiniteRotation(LocalRotation), LocalScale) * worldToParent).Translation;
                if (localPosition.IsFinite())
                {
                    LocalPosition = localPosition;
                }
            }
        }

        [IgnoredMember]
        public NitroxQuaternion Rotation
        {
            get
            {
                if (Parent == null)
                {
                    return LocalRotation;
                }
                // Decomposing a parent without size gives no rotation; the stored one is the best there is then.
                if (!Matrix4x4.Decompose(Parent.LocalToWorldMatrix, out Vector3 _, out Quaternion parentRotation, out Vector3 _) || !((NitroxQuaternion)parentRotation).IsFinite())
                {
                    return LocalRotation;
                }
                return (NitroxQuaternion)parentRotation * LocalRotation;
            }
            set
            {
                if (Parent == null)
                {
                    LocalRotation = value;
                    return;
                }
                if (!TryGetWorldToParent(out Matrix4x4 worldToParent))
                {
                    return;
                }
                Matrix4x4 matrix = Matrix4x4Extension.Compose(LocalPosition, value, LocalScale) * worldToParent;
                if (Matrix4x4.Decompose(matrix, out Vector3 _, out Quaternion rotation, out Vector3 _) && ((NitroxQuaternion)rotation).IsFinite())
                {
                    LocalRotation = (NitroxQuaternion)rotation;
                }
            }
        }

        // What new NitroxTransform() makes, kept by entities without a place of their own (a Scanner Room).
        public bool IsEmpty() => LocalPosition == NitroxVector3.Zero && LocalRotation == default && LocalScale == NitroxVector3.Zero;

        // An empty parent cannot be inverted, so a child of it stays relative to the world.
        public void SetParent(NitroxTransform? parent, bool worldPositionStays = true)
        {
            if (parent != null && parent.IsEmpty())
            {
                parent = null;
            }

            if (!worldPositionStays)
            {
                Parent = parent;
                return;
            }

            NitroxVector3 position = Position;
            NitroxQuaternion rotation = Rotation;

            Parent = parent;

            Position = position;
            Rotation = rotation;
        }

        private bool TryGetWorldToParent(out Matrix4x4 worldToParent) => Matrix4x4.Invert(Parent!.LocalToWorldMatrix, out worldToParent) && IsFinite(worldToParent);

        private static bool IsFinite(Matrix4x4 m) =>
            new NitroxQuaternion(m.M11, m.M12, m.M13, m.M14).IsFinite() && new NitroxQuaternion(m.M21, m.M22, m.M23, m.M24).IsFinite() &&
            new NitroxQuaternion(m.M31, m.M32, m.M33, m.M34).IsFinite() && new NitroxQuaternion(m.M41, m.M42, m.M43, m.M44).IsFinite();

        // A NaN in the rotation would turn the composed position into NaN as well.
        private static NitroxQuaternion ToFiniteRotation(NitroxQuaternion rotation) => rotation.IsFinite() ? rotation : NitroxQuaternion.Identity;

        public bool IsFinite() => LocalPosition.IsFinite() && LocalRotation.IsFinite() && LocalScale.IsFinite();

        public NitroxTransform() { }

        public NitroxTransform(NitroxVector3 localPosition, NitroxQuaternion localRotation, NitroxVector3 scale)
        {
            LocalPosition = localPosition;
            LocalRotation = localRotation;
            LocalScale = scale;
        }

        public override string ToString()
        {
            return $"(Position: {Position}, LocalPosition: {LocalPosition}, Rotation: {Rotation}, LocalRotation: {LocalRotation}, LocalScale: {LocalScale})";
        }
    }
}
