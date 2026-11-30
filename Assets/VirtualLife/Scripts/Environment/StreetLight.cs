using UnityEngine;

namespace VirtualLife.World
{
    /// <summary>
    /// Prepared for the future day/night cycle. Lamps are OFF by default (no realtime lights now).
    /// A later stage calls SetNight(true) at dusk.
    /// </summary>
    public sealed class StreetLight : MonoBehaviour
    {
        [SerializeField] private Light lamp;
        [SerializeField] private Renderer lampHead;
        [SerializeField] private Color emissionColor = new(1f, 0.85f, 0.55f);

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;

        public void SetNight(bool on)
        {
            if (lamp != null) lamp.enabled = on;
            if (lampHead == null) return;
            block ??= new MaterialPropertyBlock();
            lampHead.GetPropertyBlock(block);
            block.SetColor(EmissionId, on ? emissionColor * 2.5f : Color.black);
            lampHead.SetPropertyBlock(block);
        }
    }
}
