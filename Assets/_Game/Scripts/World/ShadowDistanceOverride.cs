using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FalseParadise
{
    /// <summary>
    /// Увеличивает дальность теней в больших сценах (пещера огров), пока сцена активна,
    /// и возвращает прежнее значение при выходе.
    /// </summary>
    public class ShadowDistanceOverride : MonoBehaviour
    {
        [SerializeField] float shadowDistance = 140f;

        float previous = -1f;

        void OnEnable()
        {
            if (UniversalRenderPipeline.asset is UniversalRenderPipelineAsset urp)
            {
                previous = urp.shadowDistance;
                urp.shadowDistance = shadowDistance;
            }
        }

        void OnDisable()
        {
            if (previous >= 0f && UniversalRenderPipeline.asset is UniversalRenderPipelineAsset urp)
                urp.shadowDistance = previous;
        }
    }
}
