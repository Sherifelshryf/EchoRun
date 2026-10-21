using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Dresses the player's orb in the equipped cosmetics: colour (Prism cycles through hues), shape and trail
    /// style. Re-applies whenever the profile changes. Purely visual; the echo keeps its own violet look.
    /// </summary>
    public class PlayerSkin : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private TrailRenderer trail;
        [Tooltip("Emits along the path for the Sparkle trail.")]
        [SerializeField] private ParticleSystem sparkle;
        [Tooltip("One sprite per OrbShape, in enum order.")]
        [SerializeField] private Sprite[] shapes;
        [SerializeField] private Material trailMaterial;
        [Tooltip("Repeating dots texture material for the Dotted trail.")]
        [SerializeField] private Material dottedMaterial;
        [SerializeField] private float diameter = 0.55f;

        private bool prism;
        private TrailStyle style;
        private float headAlpha;
        private string appliedColor;
        private string appliedShape;
        private string appliedTrail;

        // Reused every time the trail is recoloured (Prism does it every frame), so nothing is allocated.
        private readonly Gradient gradient = new Gradient();
        private readonly GradientColorKey[] plainColors = new GradientColorKey[2];
        private readonly GradientAlphaKey[] plainAlphas = new GradientAlphaKey[3];
        private readonly GradientColorKey[] rainbowColors = new GradientColorKey[5];
        private readonly GradientAlphaKey[] rainbowAlphas = new GradientAlphaKey[3];

        private void OnEnable()
        {
            ProfileStore.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            ProfileStore.Changed -= Apply;
        }

        /// <summary>Applies the equipped colour, shape and trail (cheap if nothing changed).</summary>
        public void Apply()
        {
            CosmeticItem color = ProfileStore.EquippedItem(CosmeticCategory.OrbColor);
            CosmeticItem shape = ProfileStore.EquippedItem(CosmeticCategory.Shape);
            CosmeticItem trailItem = ProfileStore.EquippedItem(CosmeticCategory.Trail);
            if (color.Id == appliedColor && shape.Id == appliedShape && trailItem.Id == appliedTrail)
            {
                return;
            }

            appliedColor = color.Id;
            appliedShape = shape.Id;
            appliedTrail = trailItem.Id;
            prism = color.Id == "color.prism";
            int shapeIndex = (int)shape.Shape;
            if (shapes != null && shapeIndex < shapes.Length && shapes[shapeIndex] != null)
            {
                body.sprite = shapes[shapeIndex];
            }

            style = trailItem.Trail;
            ConfigureTrail();
            SetColor(prism ? Color.HSVToRGB(0f, 0.65f, 1f) : color.Color);
        }

        // Prism slowly cycles through hues (unscaled, cosmetic).
        private void Update()
        {
            if (prism)
            {
                SetColor(Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.15f, 1f), 0.65f, 1f));
            }
        }

        private void SetColor(Color color)
        {
            color.a = 1f;
            body.color = color;
            Color glowColor = color;
            glowColor.a = 0.35f;
            glow.color = glowColor;
            TintTrail(color);
        }

        // Shape of the trail for the equipped style (colours come from TintTrail).
        private void ConfigureTrail()
        {
            float time = 0.2f;
            float width = diameter * 0.75f;
            headAlpha = 0.55f;
            Material material = trailMaterial;
            bool sparkles = false;
            switch (style)
            {
                case TrailStyle.Comet:
                    time = 0.5f;
                    width = diameter * 1.1f;
                    headAlpha = 0.7f;
                    break;
                case TrailStyle.Dotted:
                    time = 0.45f;
                    width = diameter * 0.55f;
                    headAlpha = 0.85f;
                    material = dottedMaterial;
                    break;
                case TrailStyle.Sparkle:
                    width = diameter * 0.5f;
                    sparkles = true;
                    break;
                case TrailStyle.Rainbow:
                    time = 0.45f;
                    width = diameter * 0.8f;
                    break;
            }

            trail.time = time;
            trail.widthMultiplier = width;
            trail.sharedMaterial = material;
            trail.textureMode = style == TrailStyle.Dotted ? LineTextureMode.Tile : LineTextureMode.Stretch;
            ParticleSystem.EmissionModule emission = sparkle.emission;
            emission.rateOverDistance = sparkles ? 9f : 0f;
        }

        private void TintTrail(Color color)
        {
            if (style == TrailStyle.Rainbow)
            {
                rainbowColors[0] = new GradientColorKey(color, 0f);
                rainbowColors[1] = new GradientColorKey(new Color(1f, 0.35f, 0.5f), 0.25f);
                rainbowColors[2] = new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0.5f);
                rainbowColors[3] = new GradientColorKey(new Color(0.4f, 1f, 0.5f), 0.75f);
                rainbowColors[4] = new GradientColorKey(new Color(0.3f, 0.6f, 1f), 1f);
                rainbowAlphas[0] = new GradientAlphaKey(0.75f, 0f);
                rainbowAlphas[1] = new GradientAlphaKey(0.35f, 0.6f);
                rainbowAlphas[2] = new GradientAlphaKey(0f, 1f);
                gradient.SetKeys(rainbowColors, rainbowAlphas);
            }
            else
            {
                plainColors[0] = new GradientColorKey(color, 0f);
                plainColors[1] = new GradientColorKey(color, 1f);
                plainAlphas[0] = new GradientAlphaKey(headAlpha, 0f);
                plainAlphas[1] = new GradientAlphaKey(headAlpha * 0.33f, 0.5f);
                plainAlphas[2] = new GradientAlphaKey(0f, 1f);
                gradient.SetKeys(plainColors, plainAlphas);
            }

            trail.colorGradient = gradient;
            ParticleSystem.MainModule main = sparkle.main;
            main.startColor = color;
        }
    }
}
