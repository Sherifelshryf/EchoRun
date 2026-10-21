using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// Settings ▸ MOVE: shows the game arena with the fixed joystick on it; drag anywhere to place the stick.
    /// From the menu, CLASSIC / SWARM tabs switch between the portrait and landscape arena (each keeps its own
    /// spot); from the pause menu it edits the orientation being played. Works on unscaled time.
    /// </summary>
    public class StickEditor : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        [SerializeField] private GameObject editorRoot;
        [SerializeField] private RectTransform stick;
        [SerializeField] private GameObject tabsRoot;
        [SerializeField] private Button classicTab;
        [SerializeField] private Button swarmTab;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button doneButton;

        private GameManager game;
        private Canvas canvas;
        private RectTransform stickParent;
        private bool landscape;
        private bool fromMenu;
        private Action onClosed;

        public bool IsOpen => editorRoot.activeSelf;

        /// <summary>Which arena is being edited (true = landscape / Swarm).</summary>
        public bool EditingLandscape => landscape;

        public void Initialize(GameManager gameManager)
        {
            game = gameManager;
            canvas = GetComponentInParent<Canvas>(true).rootCanvas;
            stickParent = (RectTransform)stick.parent;
            classicTab.onClick.AddListener(() => SelectArena(false));
            swarmTab.onClick.AddListener(() => SelectArena(true));
            resetButton.onClick.AddListener(ResetPosition);
            doneButton.onClick.AddListener(Close);
            editorRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (Button button in new[] { classicTab, swarmTab, resetButton, doneButton })
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }
        }

        /// <param name="closed">Called when DONE is pressed (Settings shows itself again).</param>
        public void Open(Action closed)
        {
            onClosed = closed;
            fromMenu = game.State == RunState.Menu;
            tabsRoot.SetActive(fromMenu);
            editorRoot.SetActive(true);
            SelectArena(fromMenu ? game.Mode == GameMode.Swarm : game.Arena.Landscape);
        }

        public void Close()
        {
            if (fromMenu)
            {
                game.PreviewOrientation(false);
            }

            editorRoot.SetActive(false);
            SettingsStore.Save();
            onClosed?.Invoke();
        }

        public void SelectArena(bool landscapeArena)
        {
            landscape = landscapeArena;
            if (fromMenu)
            {
                game.PreviewOrientation(landscape);
            }

            classicTab.GetComponent<NeonButtonFx>().SetSelected(!landscape);
            swarmTab.GetComponent<NeonButtonFx>().SetSelected(landscape);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            Place(eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            Place(eventData.position);
        }

        /// <summary>Moves the stick centre to a screen point, kept fully on screen.</summary>
        public void Place(Vector2 screenPoint)
        {
            float radius = game.Player.JoystickRadiusPixels;
            float x = Mathf.Clamp(screenPoint.x, radius, Mathf.Max(radius, Screen.width - radius));
            float y = Mathf.Clamp(screenPoint.y, radius, Mathf.Max(radius, Screen.height - radius));
            SettingsStore.SetFixedStickPosition(landscape, new Vector2(x / Screen.width, y / Screen.height));
        }

        private void ResetPosition()
        {
            SettingsStore.SetFixedStickPosition(landscape, landscape ? SettingsStore.DefaultFixedLandscape : SettingsStore.DefaultFixedPortrait);
        }

        // The stick is drawn from the saved fraction every frame, so it stays right while the screen rotates.
        private void Update()
        {
            if (!editorRoot.activeSelf)
            {
                return;
            }

            Vector2 n = SettingsStore.FixedStickPosition(landscape);
            var screenPoint = new Vector2(n.x * Screen.width, n.y * Screen.height);
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stickParent, screenPoint, uiCamera, out Vector2 local);
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            float radius = game.Player.JoystickRadiusPixels / scale;
            stick.anchoredPosition = local;
            stick.sizeDelta = new Vector2(radius * 2f, radius * 2f);
        }
    }
}
