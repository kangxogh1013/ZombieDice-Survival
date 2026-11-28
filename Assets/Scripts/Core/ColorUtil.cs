using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 런타임 색 변경용. 머티리얼 복제 없이 MaterialPropertyBlock 사용.
    /// URP(_BaseColor) / Built-in(_Color) 둘 다 지원.
    /// </summary>
    public static class ColorUtil
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock block;

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (block == null) block = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }
    }
}
