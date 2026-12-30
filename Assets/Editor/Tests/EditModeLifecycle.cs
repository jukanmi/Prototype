using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>
    /// Unity EditMode에서는 <c>AddComponent</c> · <c>Instantiate</c> · <c>DestroyImmediate</c>가
    /// <c>Awake</c> · <c>OnEnable</c> · <c>OnDisable</c> · <c>OnDestroy</c>를 부르지 않는다.
    /// 런타임 코드에 테스트용 null 검사를 넣지 않고, 여기서 생명주기를 수동으로 맞춰 준다.
    /// </summary>
    internal static class EditModeLifecycle
    {
        private const BindingFlags LifecycleFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static void Invoke(object target, string methodName)
        {
            if (target == null) return;

            for (Type type = target.GetType(); type != null && type != typeof(MonoBehaviour) && type != typeof(object); type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(methodName, LifecycleFlags, null, Type.EmptyTypes, null);
                if (method == null) continue;

                method.Invoke(target, null);
                return;
            }
        }

        public static T AwakeEntity<T>(T body) where T : Entity
        {
            if (body == null) return null;

            var initialized = new HashSet<Component>();

            Initialize(body.GetComponent<Physics>(), initialized);
            Initialize(body.GetComponent<Combat>(), initialized);
            Initialize(body, initialized);

            // Enemy.Awake()가 Enemy.Created 이벤트로 EnemyStateTint 등을 동적 부착할 수 있다.
            foreach (MonoBehaviour mb in body.GetComponents<MonoBehaviour>())
                Initialize(mb, initialized);

            return body;
        }

        public static T AwakeComponent<T>(T component) where T : Component
        {
            if (component == null) return null;

            Invoke(component, "Awake");
            if (component is Behaviour behaviour && behaviour.enabled && component.gameObject.activeInHierarchy)
                Invoke(component, "OnEnable");

            return component;
        }

        public static void DisableComponent(Behaviour behaviour)
        {
            if (behaviour == null) return;

            behaviour.enabled = false;
            Invoke(behaviour, "OnDisable");
        }

        public static void DestroyWithLifecycle(Object obj)
        {
            if (obj == null) return;

            if (obj is GameObject go)
            {
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb is PlayerInput) continue;
                    Invoke(mb, "OnDisable");
                    Invoke(mb, "OnDestroy");
                }
            }

            Object.DestroyImmediate(obj);
        }

        private static void Initialize(Component component, HashSet<Component> initialized)
        {
            if (component == null || !initialized.Add(component)) return;
            AwakeComponent(component);
        }
    }
}
