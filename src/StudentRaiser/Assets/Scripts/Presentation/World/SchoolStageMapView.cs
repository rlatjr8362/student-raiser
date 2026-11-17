using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DefaultExecutionOrder(150)]
    public sealed class SchoolStageMapView : MonoBehaviour
    {
        private SchoolStageMap map;
        private Camera followingCamera;
        private readonly List<SpriteRenderer> props = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> discoveries = new List<SpriteRenderer>();
        private readonly List<Rect> obstacles = new List<Rect>();
        private readonly List<SpriteRenderer> walls = new List<SpriteRenderer>();
        private readonly List<Sprite> ownedSprites = new List<Sprite>();
        private Sprite[] artwork;
        private Sprite solid;
        private int centerX = int.MinValue, centerY = int.MinValue;
        private int visibleProps;
        private SchoolStageLayout previousLayout;
        public int PropPoolCount => props.Count;

        private void Start()
        {
            map = GetComponent<SchoolStageMap>(); followingCamera = Camera.main;
            var texture = Resources.Load<Texture2D>("SchoolWorld/SchoolPropsV1");
            if (texture == null) { Debug.LogError("학교 지형 그림을 불러올 수 없습니다.", this); enabled = false; return; }
            artwork = new Sprite[4];
            // Keep each complete atlas cell, including its transparent silhouette margins.
            var bounds = new[] { new Rect(0, .5f, .5f, .5f), new Rect(.5f, .5f, .5f, .5f), new Rect(0, 0, .5f, .5f), new Rect(.5f, 0, .5f, .5f) };
            for (var i = 0; i < artwork.Length; i++)
            {
                var uv = bounds[i];
                artwork[i] = Sprite.Create(texture, new Rect(uv.x * texture.width, uv.y * texture.height, uv.width * texture.width, uv.height * texture.height),
                    new Vector2(.5f, .32f), texture.width / 2f, 0, SpriteMeshType.FullRect);
                artwork[i].name = new[] { "학교 벤치", "운동장 화단", "학교 급수대", "학습 꾸러미" }[i]; ownedSprites.Add(artwork[i]);
            }
            solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1f);
            ownedSprites.Add(solid);
            map.Rebuilt += Rebuild;
            Rebuild();
        }

        private SpriteRenderer Make(string title)
        {
            var go = new GameObject(title); go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sortingOrder = -4;
            return renderer;
        }

        private void Rebuild()
        {
            centerX = centerY = int.MinValue;
            while (discoveries.Count < map.Discoveries.Length) discoveries.Add(Make("학교 탐색 지점"));
            for (var i = 0; i < discoveries.Count; i++)
            {
                if (i >= map.Discoveries.Length) { discoveries[i].enabled = false; continue; }
                var item = map.Discoveries[i]; var view = discoveries[i];
                view.sprite = artwork[item.Kind == SchoolDiscoveryKind.Fountain ? 2 : 3];
                view.transform.position = item.Position;
                view.transform.localScale = Vector3.one * (item.Kind == SchoolDiscoveryKind.Fountain ? 2.1f : 1.6f);
                view.color = Color.white;
            }
        }

        private void LateUpdate() { RefreshView(); }

        public void RefreshView()
        {
            if (map == null || artwork == null || followingCamera == null) return;
            var active = map.Active;
            for (var i = 0; i < props.Count; i++) props[i].enabled = active && i < visibleProps;
            for (var i = 0; i < discoveries.Count; i++)
            {
                discoveries[i].enabled = active && i < map.Discoveries.Length;
                if (i < map.Discoveries.Length)
                    discoveries[i].color = map.Discoveries[i].Claimed ? new Color(.65f, .65f, .65f, .38f) : Color.white;
            }
            foreach (var view in walls) view.enabled = active && map.Layout != SchoolStageLayout.Schoolyard;
            if (!active) return;
            RefreshWalls();
            var center = followingCamera.transform.position;
            var x = map.Layout == SchoolStageLayout.Passage ? 0 : Mathf.FloorToInt(center.x / SchoolStageGeometry.ChunkSize + .5f);
            var y = map.Layout == SchoolStageLayout.Hallway ? 0 : Mathf.FloorToInt(center.y / SchoolStageGeometry.ChunkSize + .5f);
            if (x == centerX && y == centerY && previousLayout == map.Layout) return;
            centerX = x; centerY = y; previousLayout = map.Layout;
            obstacles.Clear();
            for (var cy = y - 2; cy <= y + 2; cy++)
                for (var cx = x - 2; cx <= x + 2; cx++) map.Geometry.Obstacles(cx, cy, obstacles);
            visibleProps = obstacles.Count;
            while (props.Count < obstacles.Count) props.Add(Make("재사용 학교 지형"));
            for (var i = 0; i < props.Count; i++)
            {
                var view = props[i]; view.enabled = i < obstacles.Count;
                if (!view.enabled) continue;
                var rect = obstacles[i];
                var planter = map.Layout == SchoolStageLayout.Schoolyard ? i % 4 >= 2 : i % 2 == 1;
                view.sprite = artwork[planter ? 1 : 0];
                view.transform.position = rect.center;
                view.transform.localScale = Vector3.one * (rect.width / .84f);
            }
        }

        private void RefreshWalls()
        {
            if (map.Layout == SchoolStageLayout.Schoolyard) { foreach (var view in walls) view.enabled = false; return; }
            while (walls.Count < 4) walls.Add(Make("학교 통로 벽"));
            var horizontal = map.Layout == SchoolStageLayout.Hallway;
            var cameraPosition = followingCamera.transform.position;
            for (var i = 0; i < walls.Count; i++)
            {
                var view = walls[i]; var side = i % 2 == 0 ? -1f : 1f; var trim = i >= 2;
                view.enabled = true; view.sprite = solid; view.sortingOrder = -8;
                view.color = trim ? new Color32(107, 125, 101, 255) : new Color32(36, 56, 48, 255);
                var distance = SchoolStageGeometry.HalfWidth + (trim ? .07f : 16f);
                view.transform.position = horizontal ? new Vector3(cameraPosition.x, side * distance, 0) : new Vector3(side * distance, cameraPosition.y, 0);
                var thickness = trim ? .14f : 32f;
                view.transform.localScale = horizontal ? new Vector3(128f, thickness, 1) : new Vector3(thickness, 128f, 1);
            }
        }

        private void OnDestroy()
        {
            if (map != null) map.Rebuilt -= Rebuild;
            foreach (var view in props) if (view != null) Destroy(view.gameObject);
            foreach (var view in discoveries) if (view != null) Destroy(view.gameObject);
            foreach (var view in walls) if (view != null) Destroy(view.gameObject);
            foreach (var sprite in ownedSprites) if (sprite != null) Destroy(sprite);
        }
    }
}
