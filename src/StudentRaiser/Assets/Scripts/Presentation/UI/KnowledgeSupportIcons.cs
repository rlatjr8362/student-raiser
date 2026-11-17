using UnityEngine;

namespace StudentRaiser
{
    internal static class KnowledgeSupportIcons
    {
        private static readonly Sprite[] Sprites = new Sprite[KnowledgeSupportCatalog.Count];
        private static Texture2D artwork;

        internal static Sprite Get(int id)
        {
            if (Sprites[id] != null) return Sprites[id];
            if (artwork == null) artwork = Resources.Load<Texture2D>("KnowledgeUI/SupportIconsV3");
            if (artwork == null) return null;

            var item = KnowledgeSupportCatalog.Get(id);
            // The first eighteen items are six three-tier families, followed by eight accessories.
            var icon = id < 18 ? id / 3 : id - 12;
            var cell = new Vector2(artwork.width / 4f, artwork.height / 4f);
            var frame = new Rect(icon % 4 * cell.x, artwork.height - (icon / 4 + 1) * cell.y, cell.x, cell.y);
            const float worldSize = 2f / 3f;
            var sprite = Sprite.Create(artwork, frame, Vector2.one * .5f, cell.y / worldSize, 0, SpriteMeshType.FullRect);
            sprite.name = item.Title;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Sprites[id] = sprite;
            return sprite;
        }

        internal static void Draw(Rect rect, int id, bool owned)
        {
            var sprite = Get(id);
            if (sprite == null) return;
            var texture = sprite.texture;
            var frame = sprite.rect;
            var uv = new Rect(frame.x / texture.width, frame.y / texture.height,
                frame.width / texture.width, frame.height / texture.height);
            var previous = GUI.color;
            if (!owned) GUI.color = new Color(.66f, .66f, .66f, .55f);
            KnowledgeHudTheme.DrawTextureRegion(rect, texture, uv);
            GUI.color = previous;
        }
    }
}
