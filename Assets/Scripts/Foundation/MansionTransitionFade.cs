using System.Collections;
using UnityEngine;
using UnityEngine.UI;
namespace JuanCapi
{
    /// <summary>Cortina negra en pantalla completa (DontDestroyOnLoad) para fundidos limpios entre LaMansion y MansionArena.</summary>
    public sealed class MansionTransitionFade:MonoBehaviour
    {
        private const int OverlaySortingOrder=500; // Por encima de GameInterface (100) para cubrir menús y HUD durante el fundido
        private const float MinDuration=0.01f; // Duración mínima para evitar divisiones por cero en interpolación
        private static MansionTransitionFade instance;
        private Image curtain;
        private float currentAlpha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics(){instance=null;}

        private static MansionTransitionFade Ensure()
        {
            if(instance!=null)return instance;
            var go=new GameObject("Juan Capi · Fundido Mansión",typeof(Canvas),typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas=go.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=OverlaySortingOrder;
            var panel=new GameObject("Cortina",typeof(RectTransform),typeof(Image));
            panel.transform.SetParent(go.transform,false);
            var rt=panel.GetComponent<RectTransform>();
            rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;
            var img=panel.GetComponent<Image>();
            img.color=new Color(0f,0f,0f,0f);
            img.raycastTarget=false;
            instance=go.AddComponent<MansionTransitionFade>();
            instance.curtain=img;
            instance.currentAlpha=0f;
            return instance;
        }

        private void OnDestroy(){if(instance==this)instance=null;}

        public static void SetAlpha(float alpha)
        {
            var fade=Ensure();
            fade.ApplyAlpha(Mathf.Clamp01(alpha));
        }

        public static IEnumerator FadeToBlack(float duration)
        {
            var fade=Ensure();
            float start=fade.currentAlpha,span=Mathf.Max(MinDuration,duration),elapsed=0f;
            while(elapsed<span)
            {
                elapsed+=Time.unscaledDeltaTime;
                fade.ApplyAlpha(Mathf.Lerp(start,1f,Mathf.SmoothStep(0f,1f,elapsed/span)));
                yield return null;
            }
            fade.ApplyAlpha(1f);
        }

        public static IEnumerator FadeFromBlack(float duration)
        {
            var fade=Ensure();
            float start=fade.currentAlpha,span=Mathf.Max(MinDuration,duration),elapsed=0f;
            while(elapsed<span)
            {
                elapsed+=Time.unscaledDeltaTime;
                fade.ApplyAlpha(Mathf.Lerp(start,0f,Mathf.SmoothStep(0f,1f,elapsed/span)));
                yield return null;
            }
            fade.ApplyAlpha(0f);
        }

        private void ApplyAlpha(float alpha)
        {
            currentAlpha=alpha;
            if(curtain!=null)curtain.color=new Color(0f,0f,0f,alpha);
        }
    }
}
