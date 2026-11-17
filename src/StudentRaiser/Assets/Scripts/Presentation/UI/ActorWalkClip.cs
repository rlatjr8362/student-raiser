using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    // Shared, drawn poses. The original sprite stays available for skills and hitboxes.
    internal sealed class ActorWalkClip
    {
        [Serializable] private sealed class Sheet
        {
            public float cellHeight;
            public float heightScale;
            public float sourceAnchorX;
            public float sourceGroundY;
            public Frame[] frames;
        }
        [Serializable] private sealed class Frame
        { public float x, y, width, height, pivotX, pivotY; }

        private static readonly Dictionary<string, ActorWalkClip> Cache = new Dictionary<string, ActorWalkClip>();
        public readonly Sprite[] Frames;
        public readonly float HeightScale, SourceAnchorX, SourceGroundY;

        private ActorWalkClip(Texture2D texture, Sheet sheet, string id)
        {
            HeightScale = sheet.heightScale;
            SourceAnchorX = sheet.sourceAnchorX;
            SourceGroundY = sheet.sourceGroundY;
            Frames = new Sprite[sheet.frames.Length];
            for (var i = 0; i < Frames.Length; i++)
            {
                var frame = sheet.frames[i];
                Frames[i] = Sprite.Create(texture, new Rect(frame.x, frame.y, frame.width, frame.height),
                    new Vector2(frame.pivotX, frame.pivotY), sheet.cellHeight, 0, SpriteMeshType.FullRect);
                Frames[i].name = id + " walking " + i;
            }
        }

        public static ActorWalkClip Load(string id, string folder = "KnowledgeWalkV2")
        {
            var path = folder + "/" + id;
            if (Cache.TryGetValue(path, out var clip) && clip.Frames[0] != null) return clip;
            var description = Resources.Load<TextAsset>(path + "-clip");
            var texture = Resources.Load<Texture2D>(path);
            if (description == null || texture == null) return null;
            var sheet = JsonUtility.FromJson<Sheet>(description.text);
            if (sheet == null || sheet.frames == null || sheet.frames.Length != 8 || sheet.cellHeight <= 0f) return null;
            clip = new ActorWalkClip(texture, sheet, id);
            Cache[path] = clip;
            return clip;
        }
    }
}
