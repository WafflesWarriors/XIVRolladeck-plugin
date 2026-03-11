using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard : BaseCard
{
    private readonly FavoritesManager _favorites;

    public VenueCard(FavoritesManager favorites)
    {
        _favorites = favorites;
    }

    public void Draw(Venue venue)
    {
        DrawInternal(venue, true);
    }

    public void DrawTracked(Venue venue)
    {
        DrawInternal(venue, false);
    }

    private void DrawInternal(Venue venue, bool showFullActions)
    {
        BeginCard();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        ImGui.SetWindowFontScale(1.0f);

        if (!string.IsNullOrEmpty(venue.DataCenter) || !string.IsNullOrEmpty(venue.World))
            ImGui.TextDisabled($"DC: {venue.DataCenter} | {venue.World}");

        ImGui.TextDisabled($"Address: {venue.RawAddress}");

        if (venue.DjName != null)
            ImGui.Text($"DJ: {venue.DjName}");

        if (showFullActions)
        {
            var trackedLabel = _favorites.IsTracked(venue) ? "Untrack Venue" : "Track Venue";

            DrawActionBar(
                $"venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() => ImGui.SetClipboardText(venue.RawAddress))),
                
                (FontAwesomeIcon.ArrowRight, "Go to Venue", new Action(() =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream))
                    {
                        Plugin.Log.Warning($"No Lifestream command available for venue '{venue.Name}'");
                        return;
                    }

                    if (!Plugin.Lifestream.TryGoToVenue(venue.Dj.Lifestream))
                    {
                        Plugin.Log.Warning($"Failed to send Lifestream command for venue '{venue.Name}'");
                        return;
                    }
                })),
                
                (FontAwesomeIcon.ExternalLinkAlt, "Open Twitch", new Action(() =>
                {
                    if (!string.IsNullOrWhiteSpace(venue.Dj?.TwitchUrl))
                        Dalamud.Utility.Util.OpenLink(venue.Dj.TwitchUrl);
                })),
                
                (FontAwesomeIcon.Star, trackedLabel, new Action(() =>
                {
                    _favorites.ToggleVenue(venue);
                    Plugin.Log.Info($"{trackedLabel} clicked for {venue.Name}");
                })),

                (FontAwesomeIcon.AddressBook, "Save", new Action(() =>
                {
                    if (CheckEntryData(venue))
                    {
                        if (!Plugin.Lifestream.TryAddAddressBookEntry(venue.World, venue.Dj.District, venue.Dj.Ward, venue.Dj.Plot, false, false, venue.Name))
                        {
                            Plugin.Log.Warning($"Failed to add Lifestream address book entry for '{venue.Name}'");
                            return;
                        }
                
                        Plugin.Notifications.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
                        {
                            Title = "XIV Rolladeck",
                            Content = $"Created address book entry for {venue.Name}",
                            Type = Dalamud.Interface.ImGuiNotification.NotificationType.Success
                        });
                    }
                }))
            );
        }
        else
        {
            DrawActionBar(
                $"tracked_venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() => ImGui.SetClipboardText(venue.RawAddress))),
                
                (FontAwesomeIcon.ArrowRight, "Go to Venue", new Action(() =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream))
                    {
                        Plugin.Log.Warning($"No Lifestream command available for venue '{venue.Name}'");
                        return;
                    }

                    if (!Plugin.Lifestream.TryGoToVenue(venue.Dj.Lifestream))
                    {
                        Plugin.Log.Warning($"Failed to send Lifestream command for venue '{venue.Name}'");
                        return;
                    }
                }))
            );
        }

        EndCard();
    }
}