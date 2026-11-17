using UnityEngine;

namespace StudentRaiser
{
    internal static class RunWeaponArtwork
    {
        internal const float ReferencePencilAlphaFraction = 0.852472089f;
        private static readonly Texture2D[] Artworks = new Texture2D[10];
        private static readonly Rect[] Frames =
        {
            new Rect(225, 39, 795, 1166), // Approved original compass.
            new Rect(96, 145, 1061, 909), // Paper plane.
            new Rect(176, 103, 903, 987), // Ink.
            new Rect(131, 107, 966, 978), // Chalk.
            new Rect(144, 88, 964, 1030), // Static.
            new Rect(143, 76, 993, 1061), // Bell.
            new Rect(140, 136, 981, 964), // Trail.
            new Rect(123, 128, 998, 1007), // Axis.
            new Rect(189, 145, 849, 932), // Apple.
            new Rect(147, 62, 951, 1111) // Guard.
        };

        internal static Sprite Load(RunUpgrade id)
        {
            var index = (int)id - (int)RunUpgrade.Compass;
            if ((uint)index >= Frames.Length) return null;
            var artwork = Artworks[index];
            if (artwork == null) Artworks[index] = artwork = Resources.Load<Texture2D>("RunBuildV1/" + id + "V1");
            if (artwork == null) return null;

            var frame = Frames[index];
            var scale = new Vector2(artwork.width / 1254f, artwork.height / 1254f);
            var rect = new Rect(frame.position * scale, frame.size * scale);
            var sprite = Sprite.Create(artwork, rect, Vector2.one * .5f,
                Mathf.Max(rect.width, rect.height) / .36f, 0, SpriteMeshType.FullRect);
            sprite.name = id.ToString();
            return sprite;
        }
    }
}
