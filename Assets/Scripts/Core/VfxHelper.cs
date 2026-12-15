using UnityEngine;

namespace JungleMathGame.Core
{
    /// <summary>
    /// Procedural lightweight 2D particle burst helper for dust, embers, and chest sparkles.
    /// </summary>
    public static class VfxHelper
    {
        private static Material cachedMaterial;
        private static Texture2D cachedCircleTex;

        public static void SpawnDust(Vector3 worldPos, int count = 7)
        {
            SpawnBurst(
                worldPos,
                count,
                new Color(0.84f, 0.78f, 0.62f, 0.85f),
                new Color(0.62f, 0.56f, 0.42f, 0f),
                minSize: 0.14f,
                maxSize: 0.28f,
                minSpeed: 1.0f,
                maxSpeed: 2.8f,
                lifetime: 0.42f,
                gravity: 0.3f,
                angleCenterDeg: 90f,
                angleSpreadDeg: 75f);
        }

        public static void SpawnEmbers(Vector3 worldPos, float dirX = 0f, int count = 10)
        {
            float baseAngle = dirX > 0.1f ? 0f : (dirX < -0.1f ? 180f : 90f);
            float spread = Mathf.Abs(dirX) > 0.1f ? 42f : 180f;

            SpawnBurst(
                worldPos,
                count,
                new Color(1f, 0.82f, 0.22f, 1f),
                new Color(1f, 0.26f, 0.05f, 0f),
                minSize: 0.12f,
                maxSize: 0.24f,
                minSpeed: 2.5f,
                maxSpeed: 6.2f,
                lifetime: 0.36f,
                gravity: -0.25f,
                angleCenterDeg: baseAngle,
                angleSpreadDeg: spread);
        }

        public static void SpawnSparkles(Vector3 worldPos, int count = 14)
        {
            SpawnBurst(
                worldPos,
                count,
                new Color(1f, 0.94f, 0.38f, 1f),
                new Color(1f, 0.78f, 0.12f, 0f),
                minSize: 0.14f,
                maxSize: 0.30f,
                minSpeed: 1.8f,
                maxSpeed: 4.8f,
                lifetime: 0.55f,
                gravity: -0.4f,
                angleCenterDeg: 90f,
                angleSpreadDeg: 180f);
        }

        private static void SpawnBurst(
            Vector3 worldPos,
            int count,
            Color startColor,
            Color endColor,
            float minSize,
            float maxSize,
            float minSpeed,
            float maxSpeed,
            float lifetime,
            float gravity,
            float angleCenterDeg,
            float angleSpreadDeg)
        {
            GameObject go = new GameObject("VFX_Burst");
            go.transform.position = worldPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = lifetime;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f;

            // Orient emission arc cleanly in 2D XY plane
            go.transform.rotation = Quaternion.Euler(0f, 0f, angleCenterDeg - angleSpreadDeg * 0.5f);
            shape.arc = angleSpreadDeg;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
                new[] { new GradientAlphaKey(startColor.a, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sortingOrder = 20;
            psr.sharedMaterial = GetParticleMaterial();

            ps.Play();
        }

        private static Material GetParticleMaterial()
        {
            if (cachedMaterial != null)
            {
                return cachedMaterial;
            }

            if (cachedCircleTex == null)
            {
                const int size = 32;
                cachedCircleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float center = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                        float a = Mathf.Clamp01(1f - d * d);
                        cachedCircleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                cachedCircleTex.Apply();
            }

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            cachedMaterial = new Material(shader) { mainTexture = cachedCircleTex };
            return cachedMaterial;
        }
    }
}
