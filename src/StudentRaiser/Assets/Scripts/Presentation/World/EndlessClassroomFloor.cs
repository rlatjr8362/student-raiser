using UnityEngine;

namespace StudentRaiser
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class EndlessClassroomFloor : MonoBehaviour
    {
        [SerializeField] private Camera followingCamera;
        [SerializeField] private Sprite tileSprite;
        [SerializeField, Min(0.1f)] private float tileSize = 2f;
        [SerializeField] private Color lightColor = new Color(0.2f, 0.28f, 0.23f);
        [SerializeField] private Color darkColor = new Color(0.17f, 0.24f, 0.2f);

        private SpriteRenderer[] tiles;
        private int columns;
        private int rows;
        private int centerX = int.MinValue;
        private int centerY = int.MinValue;

        public int TileCount => tiles == null ? 0 : tiles.Length;

        private void LateUpdate()
        {
            RefreshTiles();
        }

        public void SetCamera(Camera newCamera)
        {
            followingCamera = newCamera;
        }

        public void RefreshTiles()
        {
            if (followingCamera == null || tileSprite == null) return;
            var size = Mathf.Max(0.1f, tileSize);
            var height = followingCamera.orthographicSize * 2f;
            var neededColumns = Mathf.CeilToInt(height * followingCamera.aspect / size) + 4;
            var neededRows = Mathf.CeilToInt(height / size) + 4;
            if (neededColumns % 2 == 0) neededColumns++;
            if (neededRows % 2 == 0) neededRows++;
            if (tiles == null || columns != neededColumns || rows != neededRows)
                Rebuild(neededColumns, neededRows, size);

            var x = Mathf.FloorToInt(followingCamera.transform.position.x / size);
            var y = Mathf.FloorToInt(followingCamera.transform.position.y / size);
            if (x == centerX && y == centerY) return;
            centerX = x;
            centerY = y;
            for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                var tileX = x + column - columns / 2;
                var tileY = y + row - rows / 2;
                var tile = tiles[row * columns + column];
                tile.transform.position = new Vector3(tileX * size, tileY * size, transform.position.z);
                tile.color = ((tileX + tileY) & 1) == 0 ? lightColor : darkColor;
            }
        }

        private void Rebuild(int width, int height, float size)
        {
            if (tiles != null)
                foreach (var tile in tiles)
                {
                    if (tile == null) continue;
                    if (Application.isPlaying) Destroy(tile.gameObject);
                    else DestroyImmediate(tile.gameObject);
                }

            columns = width;
            rows = height;
            centerX = int.MinValue;
            centerY = int.MinValue;
            tiles = new SpriteRenderer[columns * rows];
            for (var i = 0; i < tiles.Length; i++)
            {
                var tile = new GameObject("Classroom Tile");
                tile.transform.SetParent(transform, false);
                tile.transform.localScale = new Vector3(size / tileSprite.bounds.size.x,
                    size / tileSprite.bounds.size.y, 1f);
                var renderer = tile.AddComponent<SpriteRenderer>();
                renderer.sprite = tileSprite;
                renderer.sortingOrder = -10;
                tiles[i] = renderer;
            }
        }
    }
}
