using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Game logos from the project's logo folder (prepared into Resources/Branding by Tools/PrepareLogos.ps1).
    public static class Branding
    {
        private static Sprite logo, splash, splashBlur;
        public static Sprite Logo => logo ? logo : logo = Resources.Load<Sprite>("Branding/logo_game");
        public static Sprite Splash => splash ? splash : splash = Resources.Load<Sprite>("Branding/splash");
        public static Sprite SplashBlur => splashBlur ? splashBlur : splashBlur = Resources.Load<Sprite>("Branding/splash_blur");
    }

    // Start-up screen (logo/logo_khoidong.png) shown once when the game opens. The picture has a sample
    // "Đang khởi động… 75%" bar painted in; a wooden plate with the real label and bar covers it.
    public sealed class LoadingScreen : MonoBehaviour
    {
        private static bool shown;
        private RectTransform fill;
        private Text percent;
        private CanvasGroup group;

        public static void ShowOnce(RectTransform canvas, float seconds = 1.8f)
        {
            if (shown || Branding.Splash == null) return;
            shown = true;
            var root = UiKit.Panel("Loading Screen", canvas, new Color32(18, 60, 40, 255), Vector2.zero, Vector2.one);
            root.GetComponent<Image>().raycastTarget = true;   // blocks taps while loading
            var screen = root.gameObject.AddComponent<LoadingScreen>();
            screen.group = root.gameObject.AddComponent<CanvasGroup>();
            // behind: the same picture filling the screen, blurred and darkened (covers the empty bands on other screen shapes)
            var backdrop = UiKit.Panel("Splash Backdrop", root, new Color(.7f, .75f, .8f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Branding.SplashBlur ? Branding.SplashBlur : Branding.Splash);
            var cover = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = 16f / 9f;
            // front: the whole picture, never cropped, so the plate below always sits on the painted bar
            var picture = UiKit.Panel("Splash", root, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Branding.Splash);
            var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;
            var shade = picture.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0, 0, 0, .5f);
            shade.effectDistance = new Vector2(0, -6);
            // positions are fractions of the picture (the painted bar sits at x .32–.68, y .07–.18)
            var plate = UiKit.Panel("Loading Plate", picture, Color.white, new Vector2(.29f, .04f), new Vector2(.71f, .2f), Jungle.Get("plate_brown"), 1.2f);
            var label = UiKit.Label("Đang khởi động…", plate, 24, new Vector2(.05f, .52f), new Vector2(.95f, .95f), true, new Color32(255, 240, 200, 255), TextAnchor.MiddleCenter);
            UiKit.AddOutline(label, new Color(0, 0, 0, .6f), 1.6f);
            UiKit.Bar("Loading Bar", plate, new Vector2(.06f, .1f), new Vector2(.94f, .48f), "bar_green", out screen.fill);
            screen.percent = UiKit.Label("0%", plate, 20, new Vector2(.06f, .1f), new Vector2(.94f, .48f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(screen.percent, new Color(0, 0, 0, .7f), 1.6f);
            root.SetAsLastSibling();
            screen.StartCoroutine(screen.Run(seconds));
        }

        private IEnumerator Run(float seconds)
        {
            // each frame adds at most 1/30 s: the first frames after start-up can take a long time (building the UI),
            // which would otherwise jump the bar straight to 100 %
            for (float t = 0; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30))
            {
                float p = Mathf.SmoothStep(0, 1, t / seconds);
                UiKit.SetBar(fill, p);
                percent.text = Mathf.RoundToInt(p * 100) + "%";
                transform.SetAsLastSibling();
                yield return null;
            }
            UiKit.SetBar(fill, 1);
            percent.text = "100%";
            yield return new WaitForSecondsRealtime(.2f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .4f)
            {
                group.alpha = 1 - t;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
