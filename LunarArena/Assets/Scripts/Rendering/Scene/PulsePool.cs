namespace Lunar.Graphics
{
    using UnityEngine;

    // Transient effects borrow a fixed pool. Persistent beacons use the same material
    // and per-renderer overrides but never consume a transient slot.
    internal sealed class PulsePool
    {
        private readonly Transform transform;

        internal PulsePool(Transform transform, RuntimeGraphics graphics)
        {
            this.transform = transform;
            pulseMaterial = graphics.FromShader("Pulse");
            pulseProperties = new MaterialPropertyBlock();
            for (int n = 0; n < waves.Length; n++)
                waves[n] = MakeWave();
        }

        internal sealed class Wave
        {
            public Transform tr;
            public Renderer renderer;
            public bool dust;
            public Color tint;
            public float life, length, size;
            public Vector3 drift;
        }

        private readonly Wave[] waves = new Wave[224];

        private readonly Material pulseMaterial;
        private readonly MaterialPropertyBlock pulseProperties;
        private static readonly int DustId = Shader.PropertyToID("_Dust");
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        internal void SetPulse(Wave wave, Color tint, bool dust)
        {
            // SetPropertyBlock copies the values, so all renderers can use one scratch block.
            pulseProperties.SetFloat(DustId, dust ? 1f : 0f);
            pulseProperties.SetColor(TintId, tint);
            wave.renderer.SetPropertyBlock(pulseProperties);
        }

        internal Wave MakeWave()
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(obj.GetComponent<Collider>());
            obj.name = "Impulse";
            obj.transform.SetParent(transform);
            obj.transform.rotation = Quaternion.Euler(90, 0, 0);
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = pulseMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            obj.SetActive(false);
            return new Wave{tr = obj.transform, renderer = renderer};
        }

        internal void Clear()
        {
            foreach (var w in waves)
            {
                w.life = 0;
                w.tr.gameObject.SetActive(false);
            }
        }

        internal void Emit(Vector3 p, Color tint, float diameter, float duration, bool dust = false, Vector3 drift = default)
        {
            foreach (var w in waves)
                if (w.life <= 0)
                {
                    w.tr.gameObject.SetActive(true);
                    w.tr.position = p;
                    w.tr.localScale = Vector3.one * .05f;
                    w.life = w.length = duration;
                    w.drift = drift;
                    w.size = diameter;
                    w.tint = tint;
                    w.dust = dust;
                    SetPulse(w, tint, dust);
                    return;
                }
        }

        internal void Advance(float dt)
        {
            foreach (var w in waves)
                if (w.life > 0)
                {
                    w.life -= dt;
                    if (w.life <= 0)
                    {
                        w.tr.gameObject.SetActive(false);
                        continue;
                    }

                    float f = w.life / w.length;
                    w.tr.position += w.drift * dt;
                    w.tr.localScale = Vector3.one * (w.size * (1 - .88f * f * f));
                    Color c = w.tint;
                    c.a *= f;
                    SetPulse(w, c, w.dust);
                }
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        internal bool CheckOverrides(Wave beacon, Wave[] halos)
        {
            foreach (var wave in waves)
                if (wave.renderer.sharedMaterial != pulseMaterial) return false;
            foreach (var halo in halos)
                if (halo.renderer.sharedMaterial != pulseMaterial) return false;
            SetPulse(waves[0], Color.red, true);
            SetPulse(waves[1], Color.blue, false);
            var values = new MaterialPropertyBlock();
            waves[0].renderer.GetPropertyBlock(values);
            return beacon.renderer.sharedMaterial == pulseMaterial &&
                   values.GetFloat(DustId) == 1 && values.GetColor(TintId) == Color.red;
        }
#endif
    }
}
