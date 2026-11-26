using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using SongPlayHistory.Configuration;
using SongPlayHistory.Model;
using SongPlayHistory.VoteTracker;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Object;
#if LEGATO_BEFORE_MULTIPLAYER
using VoteBadgeImage = UnityEngine.UI.RawImage;
#else
using VoteBadgeImage = UnityEngine.UI.Image;
#endif

namespace SongPlayHistory
{
    [HarmonyPatch(typeof(LevelListTableCell), nameof(LevelListTableCell.SetDataFromLevelAsync))]
    internal class SetDataFromLevelAsync
    {
        private static Sprite? _thumbsUp;
        private static Sprite? _thumbsDown;

        private static Color _upColor = new Color(0.455f, 0.824f, 0.455f, 0.8f);
        private static Color _downColor = new Color(0.824f, 0.498f, 0.455f, 0.8f);
        public static bool Prepare()
        {
            if (Plugin.Instance.BeatSaverVotingInstalled) return false;  // let BeatSaverVoting do the job
            _thumbsUp ??= LoadSpriteFromResource(@"SongPlayHistory.Assets.ThumbsUp.png");
            _thumbsDown ??= LoadSpriteFromResource(@"SongPlayHistory.Assets.ThumbsDown.png");

            return _thumbsUp != null && _thumbsDown != null;
        }

        [HarmonyAfter("com.kyle1413.BeatSaber.SongCore")]
        public static void Postfix(LevelListTableCell __instance, BeatmapLevel? __0, bool isFavorite,
            VoteBadgeImage ____favoritesBadgeImage
#if !LEGATO_BEFORE_MULTIPLAYER
            , TextMeshProUGUI? ____songBpmText
#endif
            )
        {
            if (!PluginConfig.Instance.ShowVotes) return;
            if (__0 == null) return;
#if !LEGATO_BEFORE_MULTIPLAYER
            if (____songBpmText != null)
            {
                if (float.TryParse(____songBpmText.text, out float bpm))
                {
                    ____songBpmText.text = bpm.ToString("0");
                }
            }
#endif

            VoteBadgeImage? voteIcon = null;
            foreach (var image in __instance.GetComponentsInChildren<VoteBadgeImage>())
            {
                // For performance reason, avoid using Linq.
                if (image.name == "Vote")
                {
                    voteIcon = image;
                    break;
                }
            }
            if (voteIcon == null)
            {
                voteIcon = Instantiate(____favoritesBadgeImage, __instance.transform);
                voteIcon.name = "Vote";
                voteIcon.rectTransform.sizeDelta = new Vector2(2.5f, 2.5f);
            }

            if (!isFavorite && InMenuVoteTrackingHelper.Instance?.TryGetVote(__0, out var vote) == true)
            {
                if (vote == VoteType.Upvote)
                {
                    SetVoteIcon(voteIcon, _thumbsUp);
                    voteIcon.color = _upColor;
                }
                else
                {
                    SetVoteIcon(voteIcon, _thumbsDown);
                    voteIcon.color = _downColor;
                }
                
                voteIcon.enabled = true;
            }
            else
            {
                voteIcon.enabled = false;
            }
        }

        private static void SetVoteIcon(VoteBadgeImage icon, Sprite? sprite)
        {
#if LEGATO_BEFORE_MULTIPLAYER
            icon.texture = sprite?.texture;
#else
            icon.sprite = sprite;
#endif
        }

        public static void OnUnpatch()
        {
            foreach (var image in Legato.Unity.ObjectDiscovery.FindLoaded<VoteBadgeImage>())
            {
                if (image.name == "Vote")
                {
                    Destroy(image.gameObject);
                }
            }
        }

        private static Sprite? LoadSpriteFromResource(string resourcePath)
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourcePath);
                using var ms = new MemoryStream();
                stream!.CopyTo(ms);
                
                var texture = new Texture2D(2, 2);
                texture.LoadImage(ms.ToArray());

                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0, 0));
                return sprite;
            }
            catch (Exception ex)
            {
                Plugin.Log?.Error("Error while loading a resource.\n" + ex.ToString());
                return null;
            }
        }
    }
}
