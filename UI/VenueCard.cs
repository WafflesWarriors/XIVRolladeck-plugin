using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard : BaseCard
{
    private readonly Configuration _config;
    private readonly FavoritesManager _favorites;

    public VenueCard(Configuration config, FavoritesManager favorites)
    {
        _config = config;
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

        if (_config.ShowViewerCount && venue.Dj?.ViewerCount > 0)
            ImGui.TextDisabled($"{venue.Dj.ViewerCount} viewers");

        if (showFullActions)
        {
            var trackedLabel = _favorites.IsTracked(venue) ? "Untrack Venue" : "Track Venue";

            DrawActionBar(
                $"venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() =>
                    ImGui.SetClipboardText(venue.RawAddress)
                )),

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
                    var username = ExtractTwitchUsername(venue.Dj?.TwitchUrl);
                    if (string.IsNullOrEmpty(username))
                        return;

                    var url = _config.UseRolladeckWatchPage
                        ? $"https://xivrolladeck.com/?watch={username}"
                        : $"https://www.twitch.tv/{username}";

                    Dalamud.Utility.Util.OpenLink(url);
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
                        if (!Plugin.Lifestream.TryAddAddressBookEntry(
                                venue.World ?? string.Empty,
                                venue.Dj?.District ?? string.Empty,
                                venue.Dj?.Ward ?? string.Empty,
                                venue.Dj?.Plot ?? string.Empty,
                                false,
                                false,
                                venue.Name))
                        {
                            Plugin.Log.Warning($"Failed to add Lifestream address book entry for '{venue.Name}'");
                            return;
                        }

                        Plugin.DalamudNotifications.AddNotification(
                            new Dalamud.Interface.ImGuiNotification.Notification
                            {
                                Title = "XIV Rolladeck",
                                Content = $"Created address book entry for {venue.Name}",
                                Type = Dalamud.Interface.ImGuiNotification.NotificationType.Success
                            }
                        );
                    }
                }))
            );
        }
        else
        {
            DrawActionBar(
                $"tracked_venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() =>
                    ImGui.SetClipboardText(venue.RawAddress)
                )),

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

        private bool CheckEntryData(Venue venue)
        {
            if (string.IsNullOrWhiteSpace(venue.World))
            {
                Plugin.Log.Warning($"Cannot create address book entry for '{venue.Name}' - missing world");
                return false;
            }
    
            if (string.IsNullOrWhiteSpace(venue.Dj?.District))
            {
                Plugin.Log.Warning($"Cannot create address book entry for '{venue.Name}' - missing district");
                return false;
            }
    
            if (string.IsNullOrWhiteSpace(venue.Dj?.Ward))
            {
                Plugin.Log.Warning($"Cannot create address book entry for '{venue.Name}' - missing ward");
                return false;
            }
    
            if (string.IsNullOrWhiteSpace(venue.Dj?.Plot))
            {
                Plugin.Log.Warning($"Cannot create address book entry for '{venue.Name}' - missing plot");
                return false;
            }
    
            return true;
        }
}
