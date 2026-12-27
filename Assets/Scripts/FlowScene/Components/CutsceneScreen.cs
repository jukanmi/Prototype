using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 컷신 화면 — 그림 위아래에 띠를 두고 아래 띠에 글을 한 글자씩 낸다. 그림이 없으면 게임 화면이 그대로 비친다.
    ///
    /// <list type="bullet">
    /// <item>F · Enter · 클릭 — 글이 나오는 중이면 한 번에 다 보이고, 다 나왔으면 다음 장.</item>
    /// <item>ESC 두 번 — 건너뛴다. 한 번에 넘기면 처음 보는 이야기가 실수로 사라진다.</item>
    /// </list>
    ///
    /// 떠 있는 동안 게임을 멈추고 조작을 잠근다. 닫는 것은 LateUpdate에서 한다 —
    /// Update에서 닫으면 같은 프레임의 F · Enter가 뒤의 지도 칸이나 보상까지 누른다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CutsceneScreen : MonoBehaviour
    {
        private const float LettersPerSecond = 40f;
        private const float PictureFade = 0.4f;
        private const float SkipAskSeconds = 2f;

        /// <summary>씬을 막 연 프레임은 몇백 ms다. 그대로 더하면 첫 문장이 한꺼번에 나온다.</summary>
        private const float MaxStep = 0.05f;

        private const float TopBar = 90f;
        private const float BottomBar = 250f;
        private const float SideMargin = 260f;
        private static readonly Vector2 PortraitSize = new Vector2(320f, 400f);

        private static CutsceneScreen current;

        private readonly List<CutsceneData.Page> pages = new List<CutsceneData.Page>();
        private Action onDone;
        private int index;
        private float letters;
        private float skipAskedUntil = -1f;
        private bool finished;
        private float scaleBefore;

        private Image backdrop;
        private Image pictureUnder;
        private Image pictureOver;
        private Image portrait;
        private Text speaker;
        private Text body;
        private Text hint;

        public static bool IsOpen => current != null;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterModal() => GameplayModal.Register(IsOpenNow);

        private static bool IsOpenNow() => IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;

        /// <summary>이어서 보여 준다. 이미 떠 있거나 보여 줄 장이 없으면 바로 <paramref name="onDone"/>을 부른다.</summary>
        public static void Show(IReadOnlyList<CutsceneData> cutscenes, Action onDone)
        {
            var all = new List<CutsceneData.Page>();
            foreach (CutsceneData c in cutscenes) all.AddRange(c.pages);

            if (current != null || all.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            // 부모 없이 활성 씬에 짓는다 — 그 씬과 함께 내려간다.
            current = new GameObject(nameof(CutsceneScreen), typeof(RectTransform)).AddComponent<CutsceneScreen>();
            current.pages.AddRange(all);
            current.onDone = onDone;
            current.Open();
        }

        private void Open()
        {
            scaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            PlayerInputController.SetSuspended(true);

            Build();
            ShowPage();
        }

        // ── 진행 ────────────────────────────────────────

        private CutsceneData.Page Page => pages[index];

        private int Length => Page.text != null ? Page.text.Length : 0;

        private bool Typing => letters < Length;

        private void ShowPage()
        {
            CutsceneData.Page p = Page;
            letters = 0f;
            speaker.text = p.speaker ?? "";
            body.text = CutsceneRules.Reveal(p.text, 0);

            portrait.gameObject.SetActive(p.portrait != null);
            if (p.portrait != null)
            {
                portrait.sprite = p.portrait;
                float x = p.portraitOnRight ? 1f : 0f;
                RectTransform r = portrait.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(x, 0f);
                r.anchoredPosition = new Vector2(p.portraitOnRight ? -SideMargin : SideMargin, BottomBar);
            }

            if (p.picture != null && p.picture != pictureOver.sprite) ChangePicture(p.picture);
        }

        /// <summary>앞 그림 위에 새 그림이 서서히 덮인다.</summary>
        private void ChangePicture(Sprite next)
        {
            SetPicture(pictureUnder, pictureOver.sprite, pictureOver.sprite != null ? 1f : 0f);
            SetPicture(pictureOver, next, 0f);
        }

        private static void SetPicture(Image image, Sprite sprite, float alpha)
        {
            image.sprite = sprite;
            image.color = Color.white.WithAlpha(alpha);
            if (sprite != null)
                image.GetComponent<AspectRatioFitter>().aspectRatio = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        }

        private void Update()
        {
            if (finished) return;
            ClearSelection();

            // 씬 전환 페이드가 걷히기 전에는 화면이 안 보인다. 글도 키도 기다린다.
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsBusy) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            FadePicture(dt);

            if (Typing)
            {
                letters += LettersPerSecond * dt;
                body.text = CutsceneRules.Reveal(Page.text, Mathf.FloorToInt(letters));
            }

            if (MenuKeys.CancelPressed && !GameplayModal.CancelConsumedThisFrame)
            {
                GameplayModal.ConsumeCancel();
                if (Time.unscaledTime < skipAskedUntil) finished = true;
                else skipAskedUntil = Time.unscaledTime + SkipAskSeconds;
            }
            else if (MenuKeys.ConfirmPressed) Next();

            RefreshHint();
        }

        private void Next()
        {
            if (finished || (SceneLoader.Instance != null && SceneLoader.Instance.IsBusy)) return;

            if (Typing)
            {
                letters = Length;
                body.text = Page.text;
                return;
            }

            if (index + 1 >= pages.Count) { finished = true; return; }
            index++;
            ShowPage();
        }

        private void LateUpdate()
        {
            if (!finished) return;

            // 잠금을 먼저 풀고 부른다 — 이어서 뜨는 창(전체 클리어)이 건 잠금을 이 창이 풀어 버리지 않게.
            Release();
            Destroy(gameObject);
            onDone?.Invoke();
        }

        /// <summary>닫히지 않은 채 씬이 내려가도 게임이 멈춘 채 남지 않게 한다.</summary>
        private void OnDestroy() => Release();

        private void Release()
        {
            if (current != this) return;
            current = null;
            Time.timeScale = scaleBefore;
            PlayerInputController.SetSuspended(false);
        }

        private void FadePicture(float dt)
        {
            if (pictureOver.sprite == null || pictureOver.color.a >= 1f) return;

            float a = Mathf.Min(1f, pictureOver.color.a + dt / PictureFade);
            pictureOver.color = Color.white.WithAlpha(a);
            // 첫 그림이면 게임 화면을 같이 가린다. 화면비가 달라 그림이 못 덮는 자리도 검게 된다.
            if (pictureUnder.sprite == null) backdrop.color = Color.black.WithAlpha(a);
        }

        private void RefreshHint()
        {
            hint.text = Time.unscaledTime < skipAskedUntil
                ? $"{InputHints.Cancel} 한 번 더 — 건너뛰기"
                : $"[{NextKey}] {(index + 1 < pages.Count || Typing ? "다음" : "닫기")}   ·   {InputHints.Cancel} 건너뛰기";
        }

        /// <summary>조작 컨트롤러가 없는 지도에서는 바꾼 키를 알 수 없어 Enter(게임패드 A)를 적는다.</summary>
        private static string NextKey
            => PlayerInputController.Instance != null
                ? InputHints.Key(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Interact)
                : InputHints.Submit;

        /// <summary>선택된 버튼이 남아 있으면 Enter가 그 버튼까지 누른다.</summary>
        private static void ClearSelection()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // ── 짓기 ────────────────────────────────────────

        private void Build()
        {
            UiKit.EnsureEventSystem();
            UiKit.BuildCanvas(gameObject, UiLayer.Cutscene);

            // 화면 전체가 버튼이다 — 아무 데나 눌러 넘기고, 뒤의 창은 클릭을 못 받는다.
            backdrop = UiKit.NewImage(transform, "Backdrop", Color.clear, raycast: true);
            UiKit.Stretch(backdrop.rectTransform);
            Button button = backdrop.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Next);

            pictureUnder = Picture("PictureUnder");
            pictureOver = Picture("PictureOver");

            Bar("TopBar", 1f, TopBar);

            portrait = UiKit.NewImage(transform, "Portrait", Color.white);
            portrait.preserveAspect = true;
            portrait.rectTransform.sizeDelta = PortraitSize;

            RectTransform bottom = Bar("BottomBar", 0f, BottomBar);

            speaker = UiKit.NewText(bottom, "Speaker", UiTheme.Size.Heading, UiTheme.Gold, FontStyle.Bold);
            speaker.alignment = TextAnchor.UpperLeft;
            Inset(speaker.rectTransform, bottom: BottomBar - 64f, top: 24f);

            body = UiKit.NewText(bottom, "Body", UiTheme.Size.Heading, UiTheme.TextMain, FontStyle.Normal);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.supportRichText = true;
            Inset(body.rectTransform, bottom: 52f, top: 72f);

            hint = UiKit.NewText(bottom, "Hint", UiTheme.Size.Caption, UiTheme.TextSub, FontStyle.Normal);
            hint.alignment = TextAnchor.LowerRight;
            Inset(hint.rectTransform, bottom: 18f, top: BottomBar - 48f);
            RefreshHint();
        }

        private Image Picture(string name)
        {
            Image image = UiKit.NewImage(transform, name, Color.clear);
            UiKit.Stretch(image.rectTransform);
            image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return image;
        }

        /// <summary>화면 폭을 다 쓰는 띠. <paramref name="y"/>가 1이면 위, 0이면 아래.</summary>
        private RectTransform Bar(string name, float y, float height)
        {
            RectTransform r = UiKit.NewImage(transform, name, UiTheme.InkDeep).rectTransform;
            r.anchorMin = new Vector2(0f, y);
            r.anchorMax = new Vector2(1f, y);
            r.pivot = new Vector2(0.5f, y);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(0f, height);
            return r;
        }

        private static void Inset(RectTransform r, float bottom, float top)
        {
            UiKit.Stretch(r);
            r.offsetMin = new Vector2(SideMargin, bottom);
            r.offsetMax = new Vector2(-SideMargin, -top);
        }
    }
}
