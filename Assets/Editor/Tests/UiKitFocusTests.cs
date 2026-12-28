using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Prototype.Tests
{
    /// <summary>
    /// <see cref="UiKit.Focus"/>가 현재 EventSystem의 선택을 안전하게 잡는지 검증한다.
    /// </summary>
    public class UiKitFocusTests
    {
        private GameObject eventSystemGo;
        private EventSystem eventSystem;
        private bool eventSystemEnabled;
        private GameObject buttonGo;
        private Button button;

        [SetUp]
        public void SetUp()
        {
            eventSystemGo = new GameObject("TestEventSystem");
            eventSystem = eventSystemGo.AddComponent<EventSystem>();
            // 에디트 모드는 OnEnable을 안 부른다. 직접 불러 EventSystem.current에 등록한다.
            InvokeLifecycle(eventSystem, "OnEnable");
            eventSystemEnabled = true;

            buttonGo = new GameObject("TestButton", typeof(RectTransform), typeof(Button));
            button = buttonGo.GetComponent<Button>();
        }

        [TearDown]
        public void TearDown()
        {
            if (eventSystem != null && eventSystemEnabled)
            {
                InvokeLifecycle(eventSystem, "OnDisable");
                eventSystemEnabled = false;
            }

            if (buttonGo != null) Object.DestroyImmediate(buttonGo);
            if (eventSystemGo != null) Object.DestroyImmediate(eventSystemGo);
        }

        [Test]
        public void Focus_SelectsTargetOnCurrentEventSystem()
        {
            UiKit.Focus(button);

            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(buttonGo));
        }

        [Test]
        public void Focus_NullTarget_DoesNotClearExistingSelection()
        {
            UiKit.Focus(button);
            UiKit.Focus(null);

            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(buttonGo));
        }

        [Test]
        public void Focus_WithoutEventSystem_DoesNotThrow()
        {
            InvokeLifecycle(eventSystem, "OnDisable");
            eventSystemEnabled = false;
            Assert.That(EventSystem.current, Is.Null);

            Assert.DoesNotThrow(() => UiKit.Focus(button));
        }

        private static void InvokeLifecycle(EventSystem target, string method)
        {
            MethodInfo m = typeof(EventSystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(m, Is.Not.Null, $"EventSystem.{method}을 찾지 못했다.");
            m.Invoke(target, null);
        }
    }
}
