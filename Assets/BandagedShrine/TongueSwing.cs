using System;
using UnityEngine;

namespace RelicExample.BandagedShrine
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Relic Example/Tongue Swing")]
    public sealed class TongueSwing : MonoBehaviour
    {
        [SerializeField] private Transform[] bones = Array.Empty<Transform>();
        [SerializeField, Min(0f)] private float idleSwing = 7f;
        [SerializeField, Min(0f)] private float idleFrequency = 0.85f;
        [SerializeField, Min(0f)] private float movementResponse = 1f;
        [SerializeField, Min(0.1f)] private float springFrequency = 2.8f;
        [SerializeField, Range(0.1f, 1f)] private float damping = 0.52f;
        [SerializeField, Range(1f, 18f)] private float maximumJointAngle = 12f;
        [SerializeField, Min(0f)] private float groundClearance = 0.04f;
        [SerializeField, HideInInspector] private FloorSample[] floorSamples = Array.Empty<FloorSample>();

        [Serializable]
        private struct FloorSample
        {
            public int boneA;
            public int boneB;
            public Vector3 pointA;
            public Vector3 pointB;
            public float weightB;
        }

        private Quaternion[] rest;
        private Vector2[] angles;
        private Vector2[] angularVelocities;
        private Matrix4x4[] boneToModel;
        private Vector3 previousPosition;
        private Quaternion previousRotation;
        private Vector3 previousVelocity;
        private bool hasVelocity;
        private float elapsed;

        private void Reset()
        {
            var descendants = GetComponentsInChildren<Transform>(true);
            bones = Array.FindAll(descendants, item =>
                item.name.Length == 9 && item.name.StartsWith("Tongue_", StringComparison.Ordinal) &&
                char.IsDigit(item.name[7]) && char.IsDigit(item.name[8]));
            Array.Sort(bones, (a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private void OnEnable()
        {
            Initialize();
        }

        private void OnDisable()
        {
            RestorePose();
            rest = null;
        }

        private void LateUpdate()
        {
            Simulate(Time.deltaTime);
        }

        /// <summary>Kick the tongue sideways. Negative and positive values swing in opposite directions.</summary>
        public void Whip(float strength)
        {
            if (rest == null)
                return;

            float amount = Mathf.Clamp(strength, -1f, 1f);
            for (int i = 1; i < bones.Length; i++)
            {
                float along = i / (float)(bones.Length - 1);
                float impulse = Mathf.Lerp(48f, 160f, along) * amount;
                angularVelocities[i].x = Mathf.Clamp(angularVelocities[i].x + impulse, -240f, 240f);
            }
        }

        /// <summary>Return the tongue to its bind pose after warping or respawning the model.</summary>
        public void ResetMotion()
        {
            RestorePose();
            if (angles != null)
            {
                Array.Clear(angles, 0, angles.Length);
                Array.Clear(angularVelocities, 0, angularVelocities.Length);
            }

            previousPosition = transform.position;
            previousRotation = transform.rotation;
            previousVelocity = Vector3.zero;
            hasVelocity = false;
            elapsed = 0f;
        }

        private void Initialize()
        {
            if (bones == null || bones.Length < 2)
                return;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null || (i > 0 && bones[i].parent != bones[i - 1]))
                    return;
            }

            rest = new Quaternion[bones.Length];
            angles = new Vector2[bones.Length];
            angularVelocities = new Vector2[bones.Length];
            boneToModel = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                rest[i] = bones[i].localRotation;

            ResetMotion();
        }

        private void Simulate(float deltaTime)
        {
            if (rest == null || deltaTime <= 0f)
                return;

            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            Vector3 displacement = transform.InverseTransformVector(position - previousPosition);
            if (displacement.sqrMagnitude > 4f || Quaternion.Angle(previousRotation, rotation) > 110f)
            {
                ResetMotion();
                return;
            }

            Vector3 velocity = displacement / deltaTime;
            Vector3 acceleration = hasVelocity ? (velocity - previousVelocity) / deltaTime : Vector3.zero;
            Vector3 previousForward = previousRotation * Vector3.forward;
            float yawRate = Vector3.SignedAngle(previousForward, transform.forward, transform.up) / deltaTime;
            previousVelocity = velocity;
            previousPosition = position;
            previousRotation = rotation;
            hasVelocity = true;

            float duration = Mathf.Min(deltaTime, 0.05f);
            elapsed += duration;
            float stepLimit = Mathf.Min(1f / 120f, 0.15f / (2f * Mathf.PI * springFrequency));
            int stepCount = Mathf.Max(1, Mathf.CeilToInt(duration / stepLimit));
            float step = duration / stepCount;
            float omega = 2f * Mathf.PI * springFrequency;
            float stiffness = omega * omega;
            float drag = 2f * damping * omega;
            float lateral = Mathf.Clamp(-acceleration.x * 0.055f - yawRate * 0.004f, -1f, 1f);
            float vertical = Mathf.Clamp(acceleration.z * 0.04f - acceleration.y * 0.05f, -1f, 1f);

            for (int i = 1; i < bones.Length; i++)
            {
                float along = i / (float)(bones.Length - 1);
                float influence = along * along;
                float phase = elapsed * idleFrequency * (2f * Mathf.PI) - along * 2.1f;
                Vector2 target = new Vector2(
                    Mathf.Sin(phase) * idleSwing + lateral * 10f * movementResponse,
                    Mathf.Cos(phase * 2f) * idleSwing * 0.13f + vertical * 5f * movementResponse);
                target *= influence;

                float limit = maximumJointAngle * Mathf.Lerp(0.24f, 1f, influence);
                for (int substep = 0; substep < stepCount; substep++)
                {
                    angularVelocities[i] += ((target - angles[i]) * stiffness - angularVelocities[i] * drag) * step;
                    Vector2 next = angles[i] + angularVelocities[i] * step;
                    Vector2 limited = Vector2.ClampMagnitude(next, limit);
                    if (next.sqrMagnitude > limit * limit)
                        angularVelocities[i] -= limited * Mathf.Max(0f,
                            Vector2.Dot(angularVelocities[i], limited) / (limit * limit));
                    angles[i] = limited;
                }

            }

            ApplyPose(1f);
            if (floorSamples.Length == 0 || LowestTonguePoint() >= groundClearance)
                return;

            // Neutral is above the feet. Back off the swing just enough to clear that plane.
            float safe = 0f;
            float blocked = 1f;
            for (int check = 0; check < 6; check++)
            {
                float fraction = (safe + blocked) * 0.5f;
                ApplyPose(fraction);
                if (LowestTonguePoint() >= groundClearance)
                    safe = fraction;
                else
                    blocked = fraction;
            }

            ApplyPose(safe);
            for (int i = 1; i < bones.Length; i++)
            {
                angles[i] *= safe;
                angularVelocities[i] *= 0.65f;
            }
        }

        private void ApplyPose(float influence)
        {
            for (int i = 1; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                Quaternion worldToParent = Quaternion.Inverse(bone.parent.rotation);
                Vector3 yawAxis = worldToParent * transform.up;
                Vector3 pitchAxis = worldToParent * transform.right;
                bone.localRotation = Quaternion.AngleAxis(angles[i].x * influence, yawAxis) *
                    Quaternion.AngleAxis(angles[i].y * influence, pitchAxis) * rest[i];
            }
        }

        private float LowestTonguePoint()
        {
            Matrix4x4 worldToModel = transform.worldToLocalMatrix;
            for (int i = 0; i < bones.Length; i++)
                boneToModel[i] = worldToModel * bones[i].localToWorldMatrix;

            float lowest = float.PositiveInfinity;
            foreach (FloorSample sample in floorSamples)
            {
                float a = boneToModel[sample.boneA].MultiplyPoint3x4(sample.pointA).y;
                float height = a;
                if (sample.weightB > 0f)
                {
                    float b = boneToModel[sample.boneB].MultiplyPoint3x4(sample.pointB).y;
                    height = Mathf.Lerp(a, b, sample.weightB);
                }
                lowest = Mathf.Min(lowest, height);
            }
            return lowest;
        }

        private void RestorePose()
        {
            if (rest == null)
                return;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                    bones[i].localRotation = rest[i];
            }
        }
    }
}
