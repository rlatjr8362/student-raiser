#if UNITY_EDITOR || DEVELOPMENT_BUILD || RUN_BUILD_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace StudentRaiser
{
    internal sealed partial class RunBuildQa
    {
        private IEnumerator TitleMotionChecks(string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            Application.logMessageReceived += (message, trace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                File.WriteAllText(output + ".failure.txt", message + "\n" + trace);
                Application.Quit(21);
            };
            Time.captureDeltaTime = 0;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            GameTitleScreen.Show();
            var checks = new List<string>();
            Action<bool, string> check = (pass, label) =>
            { if (!pass) throw new InvalidOperationException(label); checks.Add("PASS: " + label); };
            yield return new WaitForSecondsRealtime(1.5f);
            var title = FindAnyObjectByType<GameTitleScreen>();
            check(title != null && GameTitleScreen.WaitingForStart && Time.timeScale == 0, "Title waits with paused gameplay");
            var canvas = title.GetComponentInChildren<Canvas>();
            check(canvas != null && !canvas.pixelPerfect, "Fractional geometry enabled");
            var images = canvas.GetComponentsInChildren<RawImage>(true);
            check(images.Length == 17, "All 11 moving subjects, fixed student, room and UI loaded");
            var fixedImages = images.Where(i => i.name.StartsWith("Fixed", StringComparison.Ordinal)).ToArray();
            var fixedPositions = fixedImages.Select(i => i.rectTransform.position).ToArray();
            var fixedScales = fixedImages.Select(i => i.rectTransform.lossyScale).ToArray();
            var moving = images.Where(i => !i.name.StartsWith("Fixed", StringComparison.Ordinal)).ToArray();
            var startingPositions = moving.Select(i => i.rectTransform.position).ToArray();
            var changed = new bool[moving.Length];
            var frameTimes = new List<float>();
            var button = images.Single(i => i.name == "Floating start button").rectTransform;
            var previousButton = button.position;
            var maxButtonStep = 0f;
            var fractionalButtonFrames = 0;
            var sample = 0;
            var start = Time.realtimeSinceStartup;
            var skipTiming = 0;
            while (Time.realtimeSinceStartup - start < 8f)
            {
                yield return new WaitForEndOfFrame();
                for (var i = 0; i < fixedImages.Length; i++)
                    if (fixedImages[i].rectTransform.position != fixedPositions[i]
                        || fixedImages[i].rectTransform.lossyScale != fixedScales[i])
                        throw new InvalidOperationException("A fixed title element moved: " + fixedImages[i].name);
                for (var i = 0; i < moving.Length; i++)
                    changed[i] |= Vector3.Distance(moving[i].rectTransform.position, startingPositions[i]) > .3f;
                maxButtonStep = Mathf.Max(maxButtonStep, Vector3.Distance(previousButton, button.position));
                if (Mathf.Abs(button.position.y - Mathf.Round(button.position.y)) > .03f) fractionalButtonFrames++;
                previousButton = button.position;
                if (skipTiming == 0) frameTimes.Add(Time.unscaledDeltaTime);
                else skipTiming--;
                if (Time.realtimeSinceStartup - start >= sample * 2f)
                {
                    var capture = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(output + ".frame-" + sample + ".png", capture.EncodeToPNG());
                    Destroy(capture);
                    sample++; skipTiming = 3;
                }
            }
            check(changed.All(x => x), "Each boss, miniboss, book and button moved independently");
            check(fractionalButtonFrames > 30 && maxButtonStep < .3f, "Start button moves in subpixel steps without jumps");
            check(Time.timeScale == 0 && !NotebookOpening.IsPlaying, "Motion does not advance combat or start intro");
            checks.Add("Static transforms unchanged across " + frameTimes.Count + " sampled frames");
            frameTimes.Sort();
            checks.Add("Median frame ms=" + (frameTimes[frameTimes.Count / 2] * 1000f).ToString("F2")
                + "; p95 frame ms=" + (frameTimes[(int)(frameTimes.Count * .95f)] * 1000f).ToString("F2")
                + "; max button step pixels=" + maxButtonStep.ToString("F4"));
            Screen.SetResolution(844, 390, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(.8f);
            yield return new WaitForEndOfFrame();
            var wideCapture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(output + ".wide.png", wideCapture.EncodeToPNG());
            Destroy(wideCapture);
            var bounds = title.StartButtonRect;
            check(bounds.xMin >= 0 && bounds.xMax <= Screen.width && bounds.yMin >= 0 && bounds.yMax <= Screen.height,
                "Wide-layout button stays on screen");
            GameTitleScreen.BeginGame();
            GameTitleScreen.BeginGame();
            check(!canvas.gameObject.activeSelf && NotebookOpening.IsPlaying
                && FindObjectsByType<NotebookOpening>(FindObjectsSortMode.None).Length == 1,
                "Start hides all title layers immediately and opens exactly one intro");
            yield return new WaitForSecondsRealtime(2f);
            yield return new WaitForEndOfFrame();
            var introCapture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(output + ".intro.png", introCapture.EncodeToPNG());
            Destroy(introCapture);
            File.WriteAllLines(output, checks);
            Debug.Log("TITLE_MOTION_QA_PASS " + output);
            Application.Quit(0);
        }
    }
}
#endif
