using System;
using System.Collections;
using System.Reflection;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Verifies that persisted settings change the live touch layout, look
    /// sensitivity and input zones (right-handed and mirrored left-handed).
    /// </summary>
    public sealed class TouchSettingsPlayModeTests
    {
        private GraphicsPreset _graphics;
        private float _master;
        private float _music;
        private float _sfx;
        private float _sensitivity;
        private float _scale;
        private float _opacity;
        private bool _left;
        private bool _fps;
        private bool _awake;

        [SetUp]
        public void CaptureAndReset()
        {
            _graphics = AppSettings.Graphics;
            _master = AppSettings.MasterVolume;
            _music = AppSettings.MusicVolume;
            _sfx = AppSettings.SfxVolume;
            _sensitivity = AppSettings.AimSensitivity;
            _scale = AppSettings.TouchButtonScale;
            _opacity = AppSettings.TouchButtonOpacity;
            _left = AppSettings.LeftHanded;
            _fps = AppSettings.ShowFps;
            _awake = AppSettings.KeepAwake;

            AppSettings.AimSensitivity = AppSettings.DefaultAimSensitivity;
            AppSettings.TouchButtonScale = AppSettings.DefaultTouchButtonScale;
            AppSettings.TouchButtonOpacity = AppSettings.DefaultTouchButtonOpacity;
            AppSettings.LeftHanded = AppSettings.DefaultLeftHanded;
            AppSettings.ShowFps = AppSettings.DefaultShowFps;
        }

        [TearDown]
        public void Restore()
        {
            AppSettings.AimSensitivity = _sensitivity;
            AppSettings.TouchButtonScale = _scale;
            AppSettings.TouchButtonOpacity = _opacity;
            AppSettings.LeftHanded = _left;
            AppSettings.ShowFps = _fps;
            AppSettings.KeepAwake = _awake;
            AppSettings.MasterVolume = _master;
            AppSettings.MusicVolume = _music;
            AppSettings.SfxVolume = _sfx;
            AppSettings.Graphics = _graphics;
        }

        [UnityTest]
        public IEnumerator LeftHandedLayout_MirrorsStickAndButtons()
        {
            yield return null;

            AppSettings.LeftHanded = false;
            var touch = new TouchControls();
            float width = GetField<float>(touch, "_width");
            Vector2 rightStick = GetField<Vector2>(touch, "_stickHome");
            object fire = GetField<object>(touch, "_fire");
            float rightFireX = GetField<float>(fire, "X");
            Assert.Less(rightStick.x, width * 0.5f, "Right-handed stick should sit on the left.");
            Assert.Greater(rightFireX, width * 0.5f, "Right-handed FIRE should sit on the right.");

            AppSettings.LeftHanded = true;
            InvokePrivate(touch, "Layout");
            Vector2 leftStick = GetField<Vector2>(touch, "_stickHome");
            float leftFireX = GetField<float>(fire, "X");
            Assert.Greater(leftStick.x, width * 0.5f, "Left-handed stick should sit on the right.");
            Assert.Less(leftFireX, width * 0.5f, "Left-handed FIRE should sit on the left.");
            Assert.AreEqual(width - rightStick.x, leftStick.x, 0.01f, "Stick should mirror exactly.");
            Assert.AreEqual(width - rightFireX, leftFireX, 0.01f, "FIRE should mirror exactly.");
        }

        [UnityTest]
        public IEnumerator TouchButtonScale_ScalesEveryTouchButton()
        {
            yield return null;

            AppSettings.LeftHanded = false;
            AppSettings.TouchButtonScale = 1f;
            var touch = new TouchControls();
            object fire = GetField<object>(touch, "_fire");
            float baseRadius = GetField<float>(fire, "R");

            AppSettings.TouchButtonScale = 1.25f;
            InvokePrivate(touch, "Layout");
            float scaledRadius = GetField<float>(fire, "R");
            Assert.AreEqual(baseRadius * 1.25f, scaledRadius, 0.01f, "Button radius should follow the scale setting.");

            // The settings API clamps to the supported range.
            AppSettings.TouchButtonScale = 99f;
            InvokePrivate(touch, "Layout");
            Assert.AreEqual(AppSettings.MaxTouchButtonScale, AppSettings.TouchButtonScale);
            Assert.AreEqual(baseRadius * AppSettings.MaxTouchButtonScale, GetField<float>(fire, "R"), 0.01f);
        }

        [UnityTest]
        public IEnumerator TouchLook_SensitivityScalesDragRotation()
        {
            yield return null;

            var touch = new TouchControls();
            SetField(touch, "_lookFinger", 42);
            AppSettings.AimSensitivity = 1f;
            InvokePrivate(touch, "Move", 42, Vector2.zero, new Vector2(10f, -5f));
            touch.ConsumeLook(out float yaw1, out float pitch1);
            Assert.Greater(yaw1, 0f);
            Assert.Less(pitch1, 0f);

            SetField(touch, "_lookFinger", 42);
            AppSettings.AimSensitivity = 2f;
            InvokePrivate(touch, "Move", 42, Vector2.zero, new Vector2(10f, -5f));
            touch.ConsumeLook(out float yaw2, out float pitch2);
            Assert.AreEqual(yaw1 * 2f, yaw2, 0.001f, "Sensitivity should scale yaw drag.");
            Assert.AreEqual(pitch1 * 2f, pitch2, 0.001f, "Sensitivity should scale pitch drag.");
        }

        [UnityTest]
        public IEnumerator StickZone_MirrorsToRightSideWhenLeftHanded()
        {
            yield return null;

            AppSettings.LeftHanded = false;
            var touch = new TouchControls();
            float width = GetField<float>(touch, "_width");
            const float height = TouchControls.LogicalHeight;

            // Park the action buttons far away so only the stick zone is under test.
            MoveButtonsAway(touch);
            SetField(touch, "_stickFinger", -1);
            SetField(touch, "_lookFinger", -1);

            InvokePrivate(touch, "Begin", 7, new Vector2(width * 0.1f, height * 0.5f));
            Assert.AreEqual(7, GetField<int>(touch, "_stickFinger"),
                "Right-handed mode should claim the left edge for the movement stick.");
            Assert.AreEqual(-1, GetField<int>(touch, "_lookFinger"));
            InvokePrivate(touch, "End", 7);

            AppSettings.LeftHanded = true;
            InvokePrivate(touch, "Layout");
            MoveButtonsAway(touch);
            SetField(touch, "_stickFinger", -1);
            SetField(touch, "_lookFinger", -1);

            InvokePrivate(touch, "Begin", 8, new Vector2(width * 0.1f, height * 0.5f));
            Assert.AreEqual(-1, GetField<int>(touch, "_stickFinger"),
                "Left-handed left edge should aim, not move.");
            Assert.AreEqual(8, GetField<int>(touch, "_lookFinger"));
            InvokePrivate(touch, "End", 8);

            InvokePrivate(touch, "Begin", 9, new Vector2(width * 0.9f, height * 0.5f));
            Assert.AreEqual(9, GetField<int>(touch, "_stickFinger"),
                "Left-handed mode should claim the right edge for the movement stick.");
            InvokePrivate(touch, "End", 9);
        }

        private static void MoveButtonsAway(TouchControls touch)
        {
            FieldInfo buttonsField = typeof(TouchControls).GetField(
                "_buttons", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Array buttons = (Array)buttonsField.GetValue(touch)!;
            foreach (object button in buttons)
            {
                SetField(button, "X", 100000f);
                SetField(button, "Y", 100000f);
            }
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo? field = target.GetType().GetField(
                name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(field, $"Missing field {name} on {target.GetType().Name}.");
            return (T)field!.GetValue(target)!;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo? field = target.GetType().GetField(
                name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(field, $"Missing field {name} on {target.GetType().Name}.");
            field!.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string name, params object[] args)
        {
            MethodInfo? method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(method, $"Missing method {name} on {target.GetType().Name}.");
            method!.Invoke(target, args);
        }
    }
}
