#nullable enable
using System;
using ChaosDoom.Core.Content;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Minimal PlayFab client session. Login is deliberately non-blocking: a
    /// match starts offline even when PlayFab is unreachable, and the HUD reports
    /// the backend state. The title ID comes from <c>network.json</c> and is a
    /// public identifier; developer and server keys must never live in a client.
    /// </summary>
    public static class PlayFabSession
    {
        private const string CustomIdKey = "chaosdoom.playfab.customid";

        public static bool IsConfigured { get; private set; }
        public static bool IsLoggedIn { get; private set; }
        public static string PlayFabId { get; private set; } = string.Empty;
        public static string LastError { get; private set; } = string.Empty;
        public static bool IsLoggingIn { get; private set; }

        public static string Status
        {
            get
            {
                if (IsLoggedIn) return $"PlayFab online ({PlayFabId})";
                if (IsLoggingIn) return "PlayFab logging in...";
                if (!string.IsNullOrEmpty(LastError)) return $"PlayFab offline: {LastError}";
                return IsConfigured ? "PlayFab idle" : "PlayFab not configured";
            }
        }

        /// <summary>Starts a device/custom-ID login exactly once. Safe to call every boot.</summary>
        public static void LoginInBackground()
        {
            if (IsLoggedIn || IsLoggingIn) return;

            NetworkConfigData config;
            try
            {
                config = ContentCatalog.LoadNetwork();
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                Debug.LogWarning($"[Chaos Doom] PlayFab config unavailable: {exception.Message}");
                return;
            }

            if (string.IsNullOrWhiteSpace(config.PlayFabTitleId))
            {
                LastError = "missing title ID";
                return;
            }

            IsConfigured = true;
            IsLoggingIn = true;
            LastError = string.Empty;
            PlayFabSettings.TitleId = config.PlayFabTitleId;

            var request = new LoginWithCustomIDRequest
            {
                CustomId = GetOrCreateCustomId(),
                CreateAccount = true
            };

            PlayFabClientAPI.LoginWithCustomID(request, OnLoginSuccess, OnLoginError);
        }

        private static string GetOrCreateCustomId()
        {
            string id = PlayerPrefs.GetString(CustomIdKey, string.Empty);
            if (!string.IsNullOrEmpty(id)) return id;

            id = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(CustomIdKey, id);
            PlayerPrefs.Save();
            return id;
        }

        private static void OnLoginSuccess(LoginResult result)
        {
            IsLoggingIn = false;
            IsLoggedIn = true;
            PlayFabId = result.PlayFabId;
            Debug.Log($"[Chaos Doom] PlayFab login succeeded for player {result.PlayFabId}.");
        }

        private static void OnLoginError(PlayFabError error)
        {
            IsLoggingIn = false;
            IsLoggedIn = false;
            LastError = error.GenerateErrorReport();
            Debug.LogWarning($"[Chaos Doom] PlayFab login failed: {LastError}");
        }
    }
}
