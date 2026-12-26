#nullable enable
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Sets up the LoadingScreen and MainMenu scenes with UI elements.
    /// </summary>
    public static class SceneSetup
    {
        [MenuItem("Chaos Doom/Setup Loading Screen")]
        public static void CreateLoadingScreen()
        {
            string scenePath = "Assets/_Project/Scenes/LoadingScreen.unity";
            if (!AssetDatabase.Exists(scenePath))
            {
                Debug.LogError("LoadingScreen scene not found!");
                return;
            }

            // Load the scene
            EditorApplication.OpenScene(scenePath);

            // Create Canvas if not present
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasRenderer), typeof(EventSystem));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            // Create loading panel
            GameObject panel = GameObject.Find("LoadingPanel");
            if (panel == null)
            {
                panel = new GameObject("LoadingPanel");
                panel.transform.SetParent(canvas.transform, false);
                panel.AddComponent<RectTransform>();
                panel.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.2f, 0.9f);

                // Add progress text
                GameObject progressTextGO = new GameObject("ProgressText");
                progressTextGO.transform.SetParent(panel.transform, false);
                progressTextGO.AddComponent<Text>();
                Text progressText = progressTextGO.GetComponent<Text>();
                progressText.font = Resources.GetBuiltinFont("Arial.ttf");
                progressText.fontSize = 36;
                progressText.alignment = TextAnchor.MiddleCenter;
                progressText.text = "0%";
                progressText.color = Color.white;

                // Add loading message text
                GameObject messageGO = new GameObject("LoadingMessage");
                messageGO.transform.SetParent(panel.transform, false);
                Text messageText = messageGO.AddComponent<Text>();
                messageText.font = Resources.GetBuiltinFont("Arial.ttf");
                messageText.fontSize = 20;
                messageText.alignment = TextAnchor.MiddleCenter;
                messageText.color = Color.gray;
                messageText.text = "Preparing content…
";
                // Position message below progress text
                RectTransform messageRect = messageText.rectTransform;
                messageRect.anchoredPosition = new Vector2(0, -50);
                messageRect.sizeDelta = new Vector2(400, 40);

                // Add progress bar background
                GameObject backgroundGO = new GameObject("ProgressBackground");
                backgroundGO.transform.SetParent(panel.transform, false);
                backgroundGO.AddComponent<RectTransform>();
                Image backgroundImage = backgroundGO.AddComponent<Image>();
                backgroundImage.color = new Color(0.3f, 0.3f, 0.4f, 0.5f);
                RectTransform backgroundRect = backgroundGO.GetComponent<RectTransform>();
                backgroundRect.anchoredPosition = new Vector2(0, -100);
                backgroundRect.sizeDelta = new Vector2(400, 20);

                // Add progress fill
                GameObject fillGO = new GameObject("ProgressFill");
                fillGO.transform.SetParent(backgroundGO.transform, false);
                fillGO.AddComponent<RectTransform>();
                Image fillImage = fillGO.AddComponent<Image>();
                fillImage.color = new Color(0.2f, 0.7f, 0.9f, 1f);
                RectTransform fillRect = fillGO.GetComponent<RectTransform>();
                fillRect.anchoredPosition = Vector2.zero;
                fillRect.sizeDelta = new Vector2(0, 20);

                // Store references for the LoadingScreen script
                LoadingScreen loadingScreen = panel.AddComponent<LoadingScreen>();
                loadingScreen.progressText = progressText;
                loadingScreen.progressFill = fillImage;
                loadingScreen.loadingPanel = panel;
                loadingScreen.loadingMessageText = messageText;
            }

            Debug.Log("LoadingScreen UI setup complete");
        }

        [MenuItem("Chaos Doom/Setup Main Menu")]
        public static void CreateMainMenu()
        {
            string scenePath = "Assets/_Project/Scenes/MainMenu.unity";
            if (!AssetDatabase.Exists(scenePath))
            {
                Debug.LogError("MainMenu scene not found!");
                return;
            }

            EditorApplication.OpenScene(scenePath);

            // Create Canvas if not present
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasRenderer), typeof(EventSystem));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            // Create main menu panel
            GameObject panel = GameObject.Find("MainMenuPanel");
            if (panel == null)
            {
                panel = new GameObject("MainMenuPanel");
                panel.transform.SetParent(canvas.transform, false);
                panel.AddComponent<RectTransform>();
                Image panelImage = panel.AddComponent<Image>();
                panelImage.color = new Color(0.1f, 0.1f, 0.2f, 0.95f);
                RectTransform panelRect = panel.GetComponent<RectTransform>();
                panelRect.anchoredPosition = Vector2.zero;
                panelRect.sizeDelta = new Vector2(800, 600);

                // Add title
                GameObject titleGO = new GameObject("Title");
                titleGO.transform.SetParent(panel.transform, false);
                Text titleText = titleGO.AddComponent<Text>();
                titleText.font = Resources.GetBuiltinFont("Arial.ttf");
                titleText.fontSize = 60;
                titleText.alignment = TextAnchor.MiddleCenter;
                titleText.color = Color.white;
                titleText.text = "CHAOS DOOM";
                RectTransform titleRect = titleText.rectTransform;
                titleRect.anchoredPosition = new Vector2(0, 200);
                titleRect.sizeDelta = new Vector2(800, 60);

                // Add Play button
                GameObject playBtnGO = new GameObject("PlayButton");
                playBtnGO.transform.SetParent(panel.transform, false);
                Button playBtn = playBtnGO.AddComponent<Button>();
                playBtn.gameObject.AddComponent<Image>(); // placeholder image
                Text playText = playBtnGO.AddComponentInChildren<Text>();
                playText.font = Resources.GetBuiltinFont("Arial.ttf");
                playText.fontSize = 36;
                playText.alignment = TextAnchor.MiddleCenter;
                playText.color = Color.white;
                playText.text = "PLAY";
                RectTransform playRect = playText.rectTransform;
                playRect.anchoredPosition = new Vector2(0, 50);
                playRect.sizeDelta = new Vector2(200, 50);

                // Add Controls button
                GameObject controlsBtnGO = new GameObject("ControlsButton");
                controlsBtnGO.transform.SetParent(panel.transform, false);
                Button controlsBtn = controlsBtnGO.AddComponent<Button>();
                controlsBtn.gameObject.AddComponent<Image>();
                Text controlsText = controlsBtnGO.AddComponentInChildren<Text>();
                controlsText.font = Resources.GetBuiltinFont("Arial.ttf");
                controlsText.fontSize = 36;
                controlsText.alignment = TextAnchor.MiddleCenter;
                controlsText.color = Color.white;
                controlsText.text = "CONTROLS";
                RectTransform controlsRect = controlsText.rectTransform;
                controlsRect.anchoredPosition = new Vector2(0, -30);
                controlsRect.sizeDelta = new Vector2(200, 50);

                // Add Graphics button
                GameObject graphicsBtnGO = new GameObject("GraphicsButton");
                graphicsBtnGO.transform.SetParent(panel.transform, false);
                Button graphicsBtn = graphicsBtnGO.AddComponent<Button>();
                graphicsBtn.gameObject.AddComponent<Image>();
                Text graphicsText = graphicsBtnGO.AddComponentInChildren<Text>();
                graphicsText.font = Resources.GetBuiltinFont("Arial.ttf");
                graphicsText.fontSize = 36;
                graphicsText.alignment = TextAnchor.MiddleCenter;
                graphicsText.color = Color.white;
                graphicsText.text = "GRAPHICS";
                RectTransform graphicsRect = graphicsText.rectTransform;
                graphicsRect.anchoredPosition = new Vector2(0, -110);
                graphicsRect.sizeDelta = new Vector2(200, 50);

                // Add Quit button
                GameObject quitBtnGO = new GameObject("QuitButton");
                quitBtnGO.transform.SetParent(panel.transform, false);
                Button quitBtn = quitBtnGO.AddComponent<Button>();
                quitBtn.gameObject.AddComponent<Image>();
                Text quitText = quitBtnGO.AddComponentInChildren<Text>();
                quitText.font = Resources.GetBuiltinFont("Arial.ttf");
                quitText.fontSize = 36;
                quitText.alignment = TextAnchor.MiddleCenter;
                quitText.color = Color.white;
                quitText.text = "QUIT";
                RectTransform quitRect = quitText.rectTransform;
                quitRect.anchoredPosition = new Vector2(0, -190);
                quitRect.sizeDelta = new Vector2(200, 50);

                // Add reference to MainMenu script
                MainMenu mainMenu = panel.AddComponent<MainMenu>();
                mainMenu.mainMenuPanel = panel;
            }

            Debug.Log("MainMenu UI setup complete");
        }
    }
}