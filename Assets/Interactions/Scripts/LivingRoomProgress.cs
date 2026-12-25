using UnityEngine;

namespace CandleFlame.Interactions
{
    public sealed class LivingRoomProgress : MonoBehaviour
    {
        [System.Serializable]
        public struct LightGroup
        {
            public Renderer bulb;
            public Renderer glass;
            public Color color;
        }

        public InteractionController player;
        public FocusObject stocking;
        public FocusObject candleHolder;
        public LightGroup[] lights;

        public string BlockReason
        {
            get
            {
                bool filled = stocking && stocking.completed;
                bool lit = candleHolder && candleHolder.everLit;
                if (!filled && !lit) return "无法开启，请先给客厅圣诞袜放糖并点亮烛台";
                if (!filled) return "无法开启，请先给客厅圣诞袜放糖";
                return lit ? null : "无法开启，请先点亮客厅烛台";
            }
        }

        Material bulbMaterial;
        MaterialPropertyBlock colors;

        void Awake()
        {
            // Both the opaque core and the outer glass can emit in the imported model.
            // Share one runtime material so the original ornaments and assets stay untouched.
            colors = new MaterialPropertyBlock();
            bulbMaterial = new Material(lights[0].bulb.sharedMaterial);
            bulbMaterial.EnableKeyword("_EMISSION");
            foreach (var group in lights)
            {
                group.bulb.sharedMaterial = bulbMaterial;
                group.glass.sharedMaterial = bulbMaterial;
            }
        }

        void OnEnable()
        {
            player.Report += OnReport;
            UpdateLights();
        }

        void OnDisable()
        {
            if (player) player.Report -= OnReport;
        }

        void OnDestroy()
        {
            if (bulbMaterial) Destroy(bulbMaterial);
        }

        void OnReport(string action, string key)
        {
            if (action == "Filled") UpdateLights();
        }

        void UpdateLights()
        {
            for (int i = 0; i < lights.Length; i++)
            {
                var group = lights[i];
                bool lit = i < player.Filled;
                colors.SetColor("_Color", lit ? group.color : new Color(.09f, .08f, .07f));
                colors.SetColor("_EmissionColor", lit ? group.color * 3f : Color.black);
                group.bulb.SetPropertyBlock(colors);
                group.glass.SetPropertyBlock(colors);
            }
        }
    }
}
