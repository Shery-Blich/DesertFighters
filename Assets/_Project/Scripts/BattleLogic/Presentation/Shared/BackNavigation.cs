using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DesertFighters.Presentation
{
    /// <summary>The Back key (Escape; Android Back arrives as Escape) and the on-screen Back button share this stack of handlers: whatever opens a screen or popup pushes its handler and pops it when it closes, and a press reaches only the top one. Each handler says whether the on-screen Back button shows while it is on top. One per scene.</summary>
    public sealed class BackNavigation : MonoBehaviour
    {
        private sealed class Entry
        {
            public Action handler;
            public bool showButton;
        }

        private readonly List<Entry> entries = new List<Entry>();

        [SerializeField] private InputActionReference backAction;

        private bool enabledHere;
        private bool blocked;

        public static BackNavigation Instance { get; private set; }

        /// <summary>Whether the on-screen Back button should show: the top handler asked for it.</summary>
        public static bool ButtonVisible => Instance != null && !Instance.blocked && Instance.entries.Count > 0 && Instance.entries[Instance.entries.Count - 1].showButton;

        /// <summary>The top handler or its button flag changed.</summary>
        public static event Action Changed;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            var action = backAction.action;
            action.performed += OnBackPerformed;
            enabledHere = !action.enabled;

            if (enabledHere)
            {
                action.Enable();
            }
        }

        private void OnDisable()
        {
            var action = backAction.action;
            action.performed -= OnBackPerformed;

            if (enabledHere)
            {
                action.Disable();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void Push(Action handler, bool showButton = false)
        {
            if (Instance != null && !Instance.entries.Exists(entry => entry.handler == handler))
            {
                Instance.entries.Add(new Entry { handler = handler, showButton = showButton });
                Changed?.Invoke();
            }
        }

        public static void Pop(Action handler)
        {
            if (Instance != null && Instance.entries.RemoveAll(entry => entry.handler == handler) > 0)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Changes whether the button shows while this handler is on top. Does nothing when the handler is not on the stack.</summary>
        public static void SetShowButton(Action handler, bool showButton)
        {
            if (Instance == null)
            {
                return;
            }

            var entry = Instance.entries.Find(other => other.handler == handler);

            if (entry != null && entry.showButton != showButton)
            {
                entry.showButton = showButton;
                Changed?.Invoke();
            }
        }

        /// <summary>Does what a Back key press does: calls the top handler. Ignored while blocked.</summary>
        public static void Press()
        {
            if (Instance == null || Instance.blocked || Instance.entries.Count == 0)
            {
                return;
            }

            Instance.entries[Instance.entries.Count - 1].handler();
        }

        /// <summary>Ignores every press from now on and hides the button. Call before a scene load starts.</summary>
        public static void Block()
        {
            if (Instance != null)
            {
                Instance.blocked = true;
                Changed?.Invoke();
            }
        }

        private void OnBackPerformed(InputAction.CallbackContext context)
        {
            Press();
        }
    }
}
