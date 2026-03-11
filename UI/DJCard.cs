using Dalamud.Bindings.ImGui;
using Dalamud.Bindings.ImPlot;
using Dalamud.Interface;
using FFXIVClientStructs.FFXIV.Common.Lua;
using System;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    private readonly FavoritesManager _favorites;

    public DJCard(FavoritesManager favorites)
    {
        _favorites = favorites;
    }

    public void Draw(LiveDJ dj)
    {
        DrawInternal(dj, true);
    }

    public void DrawTracked(LiveDJ dj)
    {
        DrawInternal(dj, false);
    }

    private void DrawInternal(LiveDJ dj, bool showFullActions)
    {
        BeginCard();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);

        if (!string.IsNullOrEmpty(dj.DataCenter) && !string.IsNullOrEmpty(dj.World))
            ImGui.TextDisabled($"DC: {dj.DataCenter} | {dj.World}");

        if (!string.IsNullOrEmpty(dj.VenueName))
            ImGui.TextDisabled($"Venue: {dj.VenueName}");

        if (!string.IsNullOrEmpty(dj.Address))
            ImGui.TextDisabled($"Address: {dj.Address}");

        if (showFullActions)
        {
            var trackedLabel = _favorites.IsTracked(dj) ? "Untrack DJ" : "Track DJ";

            DrawActionBar(
                $"dj_{dj.DjName}_{dj.Address}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() => ImGui.SetClipboardText(dj.Address ?? string.Empty))),
                
                (FontAwesomeIcon.ArrowRight, "Go to Venue", new Action(() =>
                {
                    if (string.IsNullOrWhiteSpace(dj.Lifestream))
                    {
                        Plugin.Log.Warning($"No Lifestream command available for DJ '{dj.DjName}'");
                        return;
                    }

                    if (!Plugin.Lifestream.TryGoToVenue(dj.Lifestream))
                    {
                        Plugin.Log.Warning($"Failed to send Lifestream command for DJ '{dj.DjName}'");
                        return;
                    }
                })),

                (FontAwesomeIcon.ExternalLinkAlt, "Open Twitch", new Action(() =>
                {
                    if (!string.IsNullOrWhiteSpace(dj.TwitchUrl))
                        Dalamud.Utility.Util.OpenLink(dj.TwitchUrl);
                })),

                (FontAwesomeIcon.Star, trackedLabel, new Action(() =>
                {
                    _favorites.ToggleDj(dj);
                })),

                (FontAwesomeIcon.AddressBook, "Save", new Action(() =>
                {
                    if (CheckEntryData(dj))
                    {
                        if (!Plugin.Lifestream.TryAddAddressBookEntry(dj.World, dj.District, dj.Ward, dj.Plot, false, false, dj.VenueName))
                        {
                            Plugin.Log.Warning($"Failed to add Lifestream address book entry for '{dj.VenueName}'");
                            return;
                        }
                
                        Plugin.Notifications.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
                        {
                            Title = "XIV Rolladeck",
                            Content = $"Created address book entry for {dj.VenueName}",
                            Type = Dalamud.Interface.ImGuiNotification.NotificationType.Success
                        });
                    }
                }))
            );
        }
        else
        {
            DrawActionBar(
                $"tracked_dj_{dj.DjName}_{dj.Address}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() => ImGui.SetClipboardText(dj.Address ?? string.Empty))),
                
                (FontAwesomeIcon.ArrowRight, "Go to Venue", new Action(() =>
                {
                    if (string.IsNullOrWhiteSpace(dj.Lifestream))
                    {
                        Plugin.Log.Warning($"No Lifestream command available for DJ '{dj.DjName}'");
                        return;
                    }

                    if (!Plugin.Lifestream.TryGoToVenue(dj.Lifestream))
                    {
                        Plugin.Log.Warning($"Failed to send Lifestream command for DJ '{dj.DjName}'");
                        return;
                    }
                }))
            );
        }

        EndCard();
    }
}