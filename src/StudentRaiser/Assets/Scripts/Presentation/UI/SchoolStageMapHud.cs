using UnityEngine;

namespace StudentRaiser
{
    public sealed class SchoolStageMapHud : MonoBehaviour
    {
        private SchoolStageMap map;
        private SurvivalWaveDirector director;
        private SurvivalRunProgression run;
        private KnowledgeHudTheme ui;
        private bool menuOpen;
        private float previousTimeScale;
        public bool MenuOpen => menuOpen;

        private void Awake() { map = GetComponent<SchoolStageMap>(); director = GetComponent<SurvivalWaveDirector>(); run = GetComponent<SurvivalRunProgression>(); }

        // The battle map is fixed to the schoolyard; retain the API for older debug tools.
        public bool OpenMenu() => false;

        public void CloseMenu()
        {
            if (!menuOpen) return;
            menuOpen = false; Time.timeScale = previousTimeScale;
        }

        public void ChooseLayout(SchoolStageLayout layout)
        {
            if (!menuOpen) return;
            CloseMenu(); map.SelectLayout(layout);
        }

        private void Update() { if (menuOpen && Input.GetKeyDown(KeyCode.Escape)) CloseMenu(); }
        private void OnDisable() { CloseMenu(); }
        private void OnDestroy() { CloseMenu(); ui?.Dispose(); }

        private void OnGUI()
        {
            if (menuOpen) CloseMenu();
            if (map == null || !map.Active || run.ManagementOpen || run.PendingChoices > 0 || !director.IsRunning) { if (menuOpen) CloseMenu(); return; }
            ui ??= new KnowledgeHudTheme();
            var layout = ResponsiveScreenLayout.Current; var scale = layout.Scale;
            var oldMatrix = GUI.matrix; var oldDepth = GUI.depth;
            GUI.depth = -60;
            GUI.matrix = Matrix4x4.TRS(layout.Origin, Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                if (map.Notice != null && Time.unscaledTime < map.NoticeUntil)
                {
                    KnowledgeHudTheme.Fill(new Rect((layout.Width - 380) * .5f, 216, 380, 32), KnowledgeHudTheme.Ink);
                    ui.Text(new Rect((layout.Width - 366) * .5f, 220, 366, 24), map.Notice, 12, KnowledgeHudTheme.Paper, TextAnchor.MiddleCenter);
                }
            }
            finally { GUI.matrix = oldMatrix; GUI.depth = oldDepth; }
        }

    }
}
