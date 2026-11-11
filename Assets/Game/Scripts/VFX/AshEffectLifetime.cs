using UnityEngine;

namespace DarkFantasy
{
    public sealed class AshEffectLifetime : MonoBehaviour
    {
        private Material ownedMaterial;
        private Mesh ownedMesh;
        private MeshRenderer flashRenderer;
        private MaterialPropertyBlock flashProperties;
        private Color flashTint;
        private Vector3 velocity;
        private float flashAge;
        private const float FlashDuration = .29f;

        public void InitializeFlash(Mesh mesh, MeshRenderer renderer, Color tint, Vector3 motion)
        {
            ownedMesh = mesh;
            flashRenderer = renderer;
            flashTint = tint;
            velocity = motion;
            flashProperties = new MaterialPropertyBlock();
            flashProperties.SetFloat("_Flash", 1f);
            SetFlash(1f, 3.4f);
        }

        private void Update()
        {
            if (!flashRenderer) return;
            flashAge += Time.deltaTime;
            if (flashAge >= FlashDuration)
            {
                flashRenderer.enabled = false;
                Destroy(gameObject);
                return;
            }
            transform.position += velocity * Time.deltaTime;
            float peak = Mathf.Exp(-flashAge / .037f);
            float tail = Mathf.Clamp01(1f - flashAge / FlashDuration);
            SetFlash(.35f * peak + .65f * tail * tail, 1f + 2.4f * peak);
        }

        private void SetFlash(float alpha, float brightness)
        {
            flashProperties.SetColor("_FlashTint", new Color(flashTint.r * brightness, flashTint.g * brightness, flashTint.b * brightness, alpha));
            flashRenderer.SetPropertyBlock(flashProperties);
        }

        public void Initialize(Material material, float lifetime)
        {
            ownedMaterial = material;
            Destroy(gameObject, lifetime);
        }

        private void OnDestroy()
        {
            if (ownedMaterial) Destroy(ownedMaterial);
            if (ownedMesh) Destroy(ownedMesh);
        }
    }
}
