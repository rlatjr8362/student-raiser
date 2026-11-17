using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class KnowledgeTestHud
    {
        private bool damageReportOpen;
        private Vector2 damageReportScroll;
        private readonly List<RunUpgrade> damageReportSources = new List<RunUpgrade>();

        private void DrawDamageReportButton()
        {
            if (!director.DamageReport.IsComplete || director.IsRunning) return;
            if (ui.Button(new Rect(16, height - 78, 418, 28), "피해량 · DPS 보기", size: 12)) OpenDamageReport();
        }

        private void OpenDamageReport()
        {
            var report = director.DamageReport;
            if (!report.IsComplete || director.IsRunning) return;
            damageReportSources.Clear();
            damageReportSources.AddRange(report.Sources);
            damageReportSources.Sort((left, right) =>
            {
                var byDamage = report.Damage(right).CompareTo(report.Damage(left));
                return byDamage != 0 ? byDamage : left.CompareTo(right);
            });
            damageReportScroll = Vector2.zero;
            damageReportOpen = true;
            // Reuse menu pause so AUTO never replaces the report while it is being read.
            progression.SetManagementOpen(true);
        }

        private void CloseDamageReport()
        {
            damageReportOpen = false;
            progression.SetManagementOpen(false);
        }

        private void DrawDamageReport()
        {
            var report = director.DamageReport;
            var top = height - 694f;
            Dim();
            ui.PaperPanel(new Rect(16, top, 418, 610));
            ui.Text(new Rect(34, top + 16, 326, 29), "피해량 · DPS", 22, bold: true);
            ui.Text(new Rect(34, top + 49, 360, 20), $"이번 전투 {report.Seconds:0.0}초 · 누적 피해량 순", 11, KnowledgeHudTheme.Muted);
            if (ui.CloseButton(new Rect(385, top + 17, 31, 31))) CloseDamageReport();

            KnowledgeHudTheme.Frame(new Rect(34, top + 82, 382, 64), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
            ui.Text(new Rect(46, top + 88, 170, 18), "총 피해량", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(239, top + 88, 165, 18), "평균 DPS", 11, KnowledgeHudTheme.Muted);
            ui.FittedText(new Rect(46, top + 108, 170, 29), DamageNumber(report.TotalDamage), 19, 10,
                KnowledgeHudTheme.Ink, TextAnchor.MiddleLeft);
            ui.FittedText(new Rect(239, top + 108, 165, 29), DamageNumber(report.TotalDps), 19, 10,
                KnowledgeHudTheme.Ink, TextAnchor.MiddleLeft);

            ui.Text(new Rect(42, top + 154, 160, 18), "무기 / 스킬", 11, KnowledgeHudTheme.Muted);
            ui.Text(new Rect(206, top + 154, 90, 18), "피해량", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleRight);
            ui.Text(new Rect(302, top + 154, 88, 18), "DPS", 11, KnowledgeHudTheme.Muted, TextAnchor.MiddleRight);
            var rows = new Rect(34, top + 177, 382, 322);
            damageReportScroll = GUI.BeginScrollView(rows, damageReportScroll,
                new Rect(0, 0, 366, Mathf.Max(rows.height, damageReportSources.Count * 46)));
            try
            {
                for (var index = 0; index < damageReportSources.Count; index++)
                {
                    var source = damageReportSources[index];
                    var y = index * 46f;
                    KnowledgeHudTheme.Frame(new Rect(0, y, 366, 42), KnowledgeHudTheme.Card, KnowledgeHudTheme.Line);
                    var icon = new Rect(8, y + 6, 28, 28);
                    if (source == RunUpgrade.Power) ui.Item(icon, 1);
                    else DrawRunArtwork(icon, source);
                    ui.FittedText(new Rect(44, y + 5, 122, 31), DamageSourceTitle(source), 12, 10,
                        KnowledgeHudTheme.Ink, TextAnchor.MiddleLeft);
                    ui.FittedText(new Rect(172, y + 5, 90, 31), DamageNumber(report.Damage(source)), 13, 9, KnowledgeHudTheme.Ink);
                    ui.FittedText(new Rect(268, y + 5, 88, 31), DamageNumber(report.Dps(source)), 13, 9, KnowledgeHudTheme.Ink);
                }
            }
            finally { GUI.EndScrollView(); }

            ui.Text(new Rect(34, top + 507, 382, 34), "DPS = 누적 피해량 ÷ 전투 시간 · 일시정지 제외\n피해가 없는 보조 도구는 0으로 표시해요.",
                10, KnowledgeHudTheme.Muted, TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(34, top + 554, 382, 40), "결과로 돌아가기", primary: true, size: 14)) CloseDamageReport();
        }

        private string DamageSourceTitle(RunUpgrade source)
        {
            if (source == RunUpgrade.Power) return "몽당연필";
            var index = System.Array.IndexOf(RunBuildRules.Weapons, source);
            if (index >= 0 && progression.IsEvolved(source))
                return RunUpgradeCard.Get((RunUpgrade)((int)RunUpgrade.EvolvedSharp + index)).Title;
            return RunUpgradeCard.Get(source).Title;
        }

        private static string DamageNumber(double value) => value.ToString("#,##0.###");
    }
}
