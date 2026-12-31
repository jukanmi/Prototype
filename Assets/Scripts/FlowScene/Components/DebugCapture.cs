using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// <see cref="DebugKeys.CaptureLabel"/>를 누르면 지금 화면 · 최근 콘솔 로그 · 게임 상태 · 플레이 기록을 폴더 하나에 저장한다.
    /// 게임을 멈추거나 입력을 잠그지 않는다 — 어떤 창이 떠 있어도, 게임이 멈춰 있어도 눌린다.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class DebugCapture : MonoBehaviour
    {
        private const int LogLines = 500;
        private const float NoticeSeconds = 2.5f;

        private readonly DebugLogBuffer logs = new DebugLogBuffer(LogLines);

        private GameObject noticeRoot;
        private Text notice;
        private float noticeUntil;
        private bool busy;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private CombatDebug combatDebug;
        private CombatDebugPanel combatPanel;

        private void Awake() => combatDebug = gameObject.AddComponent<CombatDebug>();

        private void ToggleCombatPanel()
        {
            combatDebug.TogglePanel();
            if (combatDebug.Visible)
            {
                UiKit.EnsureEventSystem();
                combatPanel ??= new CombatDebugPanel(transform, combatDebug, RequestCapture);
            }
            combatPanel.SetVisible(combatDebug.Visible);
        }
#endif

        private void OnEnable() => Application.logMessageReceivedThreaded += logs.Add;

        private void OnDisable()
        {
            Application.logMessageReceivedThreaded -= logs.Add;
            busy = false;   // 코루틴이 도중에 끊겼을 수 있다
        }

        private void Update()
        {
            if (noticeRoot != null && noticeRoot.activeSelf && Time.unscaledTime >= noticeUntil)
                noticeRoot.SetActive(false);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugKeys.CombatPanelPressed) ToggleCombatPanel();
            if (combatDebug.Visible) combatPanel.Refresh();
#endif
            if (DebugKeys.CapturePressed) RequestCapture();
        }

        private void RequestCapture()
        {
            if (!busy) StartCoroutine(Capture());
        }

        private IEnumerator Capture()
        {
            busy = true;
            if (noticeRoot != null) noticeRoot.SetActive(false);   // 앞 알림이 사진에 안 찍히게

            // 상태는 누른 순간의 것을 적는다.
            DateTime at = DateTime.Now;
            string state = DebugReport.Describe();
            string playLog = PlayLog.Session != null ? JsonUtility.ToJson(PlayLog.Session, true) : null;

            yield return new WaitForEndOfFrame();   // 화면은 다 그려진 뒤에만 읽을 수 있다

            byte[] png = Shoot();
            string log = logs.Write();
            int errors = logs.ErrorCount;
            try
            {
                string folder = DebugCaptureFiles.Save(DebugCaptureFiles.Root, at, png, log, state, playLog);
                Notify((png != null ? "화면 · 로그 저장" : "로그만 저장(화면은 실패)")
                       + $" — {Path.GetFileName(folder)}" + (errors > 0 ? $"   ·   오류 {errors}건" : ""));
                Debug.Log($"[DebugCapture] 저장 — {folder}");
            }
            catch (Exception e)
            {
                Notify("저장하지 못했다. 디스크 공간과 폴더 권한을 확인한다.");
                Debug.LogWarning($"[DebugCapture] 저장 실패 — {e.Message}");
            }
            finally
            {
                busy = false;
            }
        }

        /// <summary>UI까지 포함한 지금 화면. 못 찍으면 null — 로그는 그래도 저장한다.</summary>
        private static byte[] Shoot()
        {
            Texture2D raw = null, opaque = null;
            try
            {
                raw = ScreenCapture.CaptureScreenshotAsTexture();
                // 알파를 뺀다. 화면 버퍼의 알파가 그대로 나가면 그림 일부가 투명하게 보인다.
                opaque = new Texture2D(raw.width, raw.height, TextureFormat.RGB24, false);
                opaque.SetPixels32(raw.GetPixels32());
                return opaque.EncodeToPNG();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[DebugCapture] 화면을 못 찍었다 — {e.Message}");
                return null;
            }
            finally
            {
                if (raw != null) Destroy(raw);
                if (opaque != null) Destroy(opaque);
            }
        }

        private void Notify(string message)
        {
            if (noticeRoot == null) Build();
            notice.text = message;
            noticeUntil = Time.unscaledTime + NoticeSeconds;
            noticeRoot.SetActive(true);
        }

        private void Build()
        {
            noticeRoot = new GameObject("CaptureNotice", typeof(RectTransform));
            noticeRoot.transform.SetParent(transform, false);
            UiKit.BuildCanvas(noticeRoot, UiLayer.DebugNotice, raycaster: false);

            Image plate = UiKit.NewImage(noticeRoot.transform, "Plate", UiTheme.InkDeep);
            UiKit.Place(plate, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 52f));

            notice = UiKit.NewText(plate.transform, "Text", UiTheme.Size.Body, UiTheme.TextMain, FontStyle.Normal);
            notice.alignment = TextAnchor.MiddleCenter;
            UiKit.Stretch(notice.rectTransform);
        }
    }
}
