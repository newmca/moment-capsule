using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MomentCapsule.Tests
{
    /// The parts that let the capsule run in a project with no host code: the saved hotkey, the
    /// rule for starting by itself, and the process-wide events an editor listens to.
    public sealed class MomentDropInTests
    {
        [Test]
        public void Settings_StartByThemselves_WithF9()
        {
            MomentSettings settings = new();

            Assert.IsTrue(settings.AutoStart);
            Assert.AreEqual("F9", settings.Hotkey);
        }

        [Test]
        public void Settings_KeepTheHotkeyAndAutoStart_ThroughJson()
        {
            MomentSettings saved = new() { AutoStart = false, Hotkey = "F7" };
            MomentSettings loaded = new();

            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(saved), loaded);

            Assert.IsFalse(loaded.AutoStart);
            Assert.AreEqual("F7", loaded.Hotkey);
        }

        [Test]
        public void Clamp_TurnsAMissingHotkeyIntoNone()
        {
            MomentSettings settings = new() { Hotkey = null };

            Assert.AreEqual(string.Empty, settings.Clamp().Hotkey);
        }

        [Test]
        public void AHotkey_ParsesAKeyName_WhateverItsCase()
        {
            MomentHotkey hotkey = MomentHotkey.Parse("f9");

            Assert.IsTrue(hotkey.IsValid);
            Assert.IsTrue(hotkey.IsSet);
        }

        [Test]
        public void AnEmptyHotkey_IsValidAndNotSet()
        {
            MomentHotkey hotkey = MomentHotkey.Parse("  ");

            Assert.IsTrue(hotkey.IsValid);
            Assert.IsFalse(hotkey.IsSet);
            Assert.IsFalse(hotkey.WasPressedThisFrame());
        }

        [Test]
        public void AnUnknownHotkey_IsInvalidAndNeverPressed()
        {
            MomentHotkey hotkey = MomentHotkey.Parse("NotAKey");

            Assert.IsFalse(hotkey.IsValid);
            Assert.IsFalse(hotkey.IsSet);
            Assert.IsFalse(hotkey.WasPressedThisFrame());
        }

        [TestCase(true, true, false, false, ExpectedResult = true, TestName = "AutoStart_InTheEditor")]
        [TestCase(true, false, true, false, ExpectedResult = true, TestName = "AutoStart_InADevelopmentBuild")]
        [TestCase(true, false, false, false, ExpectedResult = false, TestName = "NoAutoStart_InAReleaseBuild")]
        [TestCase(false, true, true, false, ExpectedResult = false, TestName = "NoAutoStart_WhenTheSettingIsOff")]
        [TestCase(true, true, true, true, ExpectedResult = false, TestName = "NoAutoStart_DuringATestRun")]
        public bool AutoStartRule(bool setting, bool isEditor, bool isDebugBuild, bool testRun)
        {
            return MomentAutoStart.ShouldStart(new MomentSettings { AutoStart = setting }, isEditor, isDebugBuild, testRun);
        }

        [Test]
        public void APress_IsAnnouncedProcessWide_WithItsId()
        {
            using TestFolder folder = new();
            MomentRecorder recorder = new(new MomentSettings { OutputDirectory = folder.Path });
            List<string> announced = new();
            Action<string> listener = announced.Add;
            MomentRecorder.AnyRequested += listener;
            try
            {
                string id = recorder.Request(1.0);

                CollectionAssert.AreEqual(new[] { id }, announced);
            }
            finally
            {
                MomentRecorder.AnyRequested -= listener;
                recorder.Flush();
            }
        }

        [Test]
        public void ASavedMoment_IsAnnouncedProcessWide()
        {
            using TestFolder folder = new();
            MomentRecorder recorder = new(new MomentSettings { OutputDirectory = folder.Path });
            List<MomentSaved> announced = new();
            Action<MomentSaved> listener = announced.Add;
            MomentRecorder.AnySaved += listener;
            try
            {
                string id = recorder.Request(1.0);
                recorder.Flush();

                Assert.AreEqual(1, announced.Count);
                Assert.AreEqual(id, announced[0].Id);
                Assert.IsTrue(announced[0].Success, announced[0].Error);
            }
            finally
            {
                MomentRecorder.AnySaved -= listener;
            }
        }
    }
}
