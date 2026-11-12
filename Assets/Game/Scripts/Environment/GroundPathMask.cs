using UnityEngine;

namespace DarkFantasy.Paths
{
    /// <summary>Applies an editor-baked route texture to existing ground; never creates geometry.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Renderer))]
    public sealed class GroundPathMask : MonoBehaviour
    {
        [SerializeField] private Texture2D mask;
        [SerializeField] private Vector4 worldBounds;
        private MaterialPropertyBlock properties;
        static readonly int MaskId = Shader.PropertyToID("_PathMask");
        static readonly int BoundsId = Shader.PropertyToID("_PathMaskBounds");
        static readonly int EnabledId = Shader.PropertyToID("_PathMaskEnabled");
        public Texture2D Mask => mask;
        public Vector4 WorldBounds => worldBounds;
        public void Configure(Texture2D texture, Vector4 bounds) { mask=texture; worldBounds=bounds; Apply(); }
        private void OnEnable() => Apply();
        private void OnValidate() => Apply();
        public void Apply()
        {
            var target=GetComponent<Renderer>(); if(!target)return;
            properties ??= new MaterialPropertyBlock(); target.GetPropertyBlock(properties);
            properties.SetTexture(MaskId,mask ? mask : Texture2D.blackTexture);
            properties.SetVector(BoundsId,worldBounds);
            properties.SetFloat(EnabledId,isActiveAndEnabled && mask && worldBounds.z>0 && worldBounds.w>0 ? 1 : 0);
            target.SetPropertyBlock(properties);
        }
        private void OnDisable()
        {
            var target=GetComponent<Renderer>();if(!target)return;
            properties ??= new MaterialPropertyBlock();target.GetPropertyBlock(properties);
            properties.SetFloat(EnabledId,0);target.SetPropertyBlock(properties);
        }
    }
}
