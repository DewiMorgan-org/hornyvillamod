using System;
using System.Collections.Generic;
using System.Linq;
using GreenT.HornyScapes.Characters;
using GreenT.HornyScapes.Characters.Skins;
using GreenT.HornyScapes.Dates.Models;
using GreenT.HornyScapes.Dates.Providers;
using GreenT.HornyScapes.Dates.Services;
using GreenT.HornyScapes.Dates.Views;
using GreenT.HornyScapes.Meta;
using GreenT.HornyScapes.Relationships.Providers;
using GreenT.Localizations;
using GreenT.Merge.Meta.RoomObjects;
using Spine.Unity;
using StripClub.Gallery;
using StripClub.Model.Cards;
using StripClub.Model.Data;
using UniRx;
using UnityEngine;
using Zenject;
using Album = GreenT.HornyScapes.Gallery.IGallery;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    internal sealed class Preview
    {
        internal readonly string Title;
        internal readonly string[] Buttons;
        internal Func<IObservable<Sprite>>[] Images = Array.Empty<Func<IObservable<Sprite>>>();
        internal int[] Models = Array.Empty<int>();
        internal Date? Date;
        internal Preview(string title, params string[] buttons) { Title = title; Buttons = buttons; }
    }

    // DateUnlockService sets InProgress as soon as the player earns a date.
    // DateRewardView also permits playback of a claimed relationship reward.
    internal static bool UnlockedDate(Date date, bool claimed) => claimed ||
        date.State.Value is EntityStatus.InProgress or EntityStatus.Complete or EntityStatus.Rewarded;

    private static Dictionary<int, Date> VideoDates(DiContainer c, out int total)
    {
        var claimed = new Dictionary<int, Date>();
        var relationships = c.TryResolve<RelationshipProvider>();
        if (relationships != null)
        {
            foreach (var relationship in relationships.Collection)
            {
                foreach (var reward in relationship.Rewards.SelectMany(group => group))
                    if (reward.IsRewarded && reward.Content is DateLinkedContent content && content.Date != null)
                        claimed[content.Date.ID] = content.Date;
            }
        }

        var all = new Dictionary<int, Date>(claimed);
        var provider = c.TryResolve<DateProvider>();
        if (provider != null)
            foreach (var date in provider.Collection)
                if (date.Steps.Count > 0 || !all.ContainsKey(date.ID)) all[date.ID] = date;

        total = all.Count;
        return all.Values.Where(d => UnlockedDate(d, claimed.ContainsKey(d.ID))).ToDictionary(d => d.ID);
    }

    private static List<Row> GalleryRows(DiContainer c)
    {
        var cards = c.Resolve<CardsCollection>();
        var names = c.TryResolve<LocalizationService>();
        var girls = c.Resolve<CharacterManager>().Collection.Where(g => cards.IsOwned(g)).GroupBy(g => g.ID).ToDictionary(g => g.Key, g => g.First());
        string Name(int id) => girls.TryGetValue(id, out var girl) ? Local(names, girl.NameKey, "Girl " + id) : "Girl " + id;
        var result = new List<Row>();
        void Add(Preview preview, string kind, int id, string owner, Func<Sprite?> icon)
        {
            string help = preview.Models.Length switch {
                _ when preview.Date != null => "Replay an unlocked Video Date using the game’s controls.",
                2 => "Original on the left, owned skin on the right. No outfit changes are saved.",
                _ => "Use Fullscreen for a larger view. Press any key or click to return."
            };
            var row = new Row(preview.Title, kind, owner, help).Fields(kind, id, owner);
            row.Media = preview;
            row.ActionNames = string.Join(" ", preview.Buttons);
            row.Icon = icon;
            result.Add(row);
        }

        static void ReadSection(Action read)
        {
            try { read(); }
            catch (Exception ex) { Plugin.Instance?.LoggerWarning("Gallery section unavailable. " + ex.GetBaseException().Message); }
        }
        ReadSection(() => {
            var album = c.TryResolve<Album>();
            if (album != null)
                foreach (var photo in album.GetMedia().OfType<ImageMedia>())
                {
                    if (photo.Info == null) continue;
                    string owner = string.Join(", ", (photo.Info.CharacterIDs ?? Array.Empty<int>()).Where(girls.ContainsKey).Select(Name));
                    Add(new Preview(UiText.T("Photo") + " " + photo.Info.ID, "View") {
                        Images = new Func<IObservable<Sprite>>[] { () => Observable.Return(photo.Image) }
                    }, "Photo", photo.Info.ID, owner, () => photo.Thumbnail);
                }
        });
        ReadSection(() => {
            foreach (var date in VideoDates(c, out _).Values.OrderBy(d => d.ID))
            {
                if (date.Steps.Count == 0) continue;
                var speakers = date.Steps.Select(p => p.CharacterID).Where(girls.ContainsKey).Distinct();
                var title = Local(names, "content.dates.name." + date.ID,
                    UiText.T("Video Date") + " " + (date.DateNumber > 0 ? date.DateNumber : date.ID));
                Add(new Preview(EventTitle(title), "Play") { Date = date },
                    "Video Date", date.ID, string.Join(", ", speakers.Select(Name)), () => date.IconData?.Icon);
            }
        });
        ReadSection(() => {
            var skins = c.TryResolve<SkinManager>()?.Collection.Where(s => s.ID != 0 && s.IsOwned).ToLookup(s => s.GirlID);
            foreach (var girl in girls.Values.OrderBy(g => g.ID))
            {
                string owner = Name(girl.ID);
                IObservable<Sprite> Card() => (girl.IsBundleDataReady ? Observable.Return(girl)
                    : c.Resolve<CharacterProvider>().Get(girl)).Select(g =>
                        g.GetBundleData()?.CardImages?.FirstOrDefault() ?? g.ProgressBarIcon);
                Add(new Preview(owner, "Card", "Villa") {
                    Images = new Func<IObservable<Sprite>>[] { Card }, Models = new[] { girl.ID }
                }, "Character", girl.ID, owner, () => girl.ProgressBarIcon);
                var illustration = girl.GetNewGirlImageFromSeparateBundle() ?? girl.GetNewGirlImageFromMainBundle();
                if (illustration)
                    Add(new Preview(owner, "View") {
                        Images = new Func<IObservable<Sprite>>[] { () => Observable.Return(illustration) }
                    }, "Artwork", girl.ID, owner, () => girl.ProgressBarIcon);
                if (skins == null) continue;
                foreach (var skin in skins[girl.ID])
                {
                    IObservable<Sprite> Outfit() => skin.IsDataEmpty
                        ? c.Resolve<SkinDataLoadingController>().InsertDataOnLoad(skin).Select(s => s.CardImage)
                        : Observable.Return(skin.Data.CardImage);
                    Add(new Preview(Local(names, skin.NameKey, "Skin " + skin.ID), "Cards", "Villa") {
                        Images = new Func<IObservable<Sprite>>[] { Card, Outfit }, Models = new[] { girl.ID, skin.ID }
                    }, "Compare", skin.ID, owner, () => skin.IsDataEmpty ? null : skin.Data.SquareIcon);
                }
            }
        });
        return result;
    }

    internal EyeView Play(Date date)
    {
        if (!GameReady() || !VideoDates(game!.Container, out _).TryGetValue(date.ID, out var current) || current.Steps.Count == 0)
            throw new InvalidOperationException("Video Date unavailable.");
        // The controller and its eye button belong to the date scene. Re-resolve
        // them together each time, since scene changes invalidate both references.
        var registry = game.Container.TryResolve<SceneContextRegistry>();
        var contexts = registry?.SceneContexts.AsEnumerable() ??
            UnityEngine.Object.FindObjectsByType<SceneContext>(FindObjectsSortMode.None);
        foreach (var context in contexts)
        {
            if (!context || context.Container == null) continue;
            var controller = context.Container.TryResolve<DateController>();
            if (controller == null) continue;
            var eye = context.Container.TryResolve<EyeView>();
            if (!eye) continue;
            if (eye.isActiveAndEnabled) throw new InvalidOperationException("Finish the current Video Date first.");
            controller.StartDate(ReplayCopy(current));
            return eye;
        }
        throw new InvalidOperationException("Video Date player unavailable. Return to the Villa and try again.");
    }

    // Native playback resets each phrase and writes completion. Give it a
    // detached script with the same asset IDs and no saved state subscribers.
    internal static Date ReplayCopy(Date date)
    {
        var copy = new Date(date.ID, date.Steps.Select(p => new DatePhrase(
            p.ID, p.Step, p.IsFade, p.CharactersVisible, p.CharacterID, p.BackgroundIds,
            p.BackgroundSoundKeys, p.SoundEffectKeys, p.IsChangingAfterEnd, p.Text, p.Name)));
        copy.SetDateNumber(date.DateNumber);
        copy.SetState(date.State.Value);
        return copy;
    }

    internal IObservable<SkeletonAnimation> LoadModel(int id)
    {
        var loader = game!.Container.Resolve<CharacterSkinLoader>();
        return ((ILoader<int, SkeletonAnimation>)loader).Load(id);
    }
}
