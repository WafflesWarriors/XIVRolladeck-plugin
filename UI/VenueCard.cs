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

    public void DrawTracked(Venue venue, bool isOffline = false)
    {
        DrawInternal(venue, false, isOffline);
    }

    private void DrawInternal(Venue venue, bool showFullActions, bool isOffline = false)
    {
        BeginCard();

        if (isOffline)
        {
            DrawOfflineVenueCard(venue);
            EndCard();
            return;
        }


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

    private void DrawOfflineVenueCard(Venue venue)
    {
        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        ImGui.SetWindowFontScale(1.0f);

        ImGui.TextDisabled($"DC: {venue.DataCenter}");
        ImGui.TextDisabled($"Address: {venue.RawAddress}");

        ImGui.Spacing();

        DrawActionBar(
            $"offline_venue_{venue.Name}",
            (FontAwesomeIcon.ExternalLinkAlt, "Open Venue", new Action(() =>
            {
                var slugName = Slugify(venue.Name);
                var slugWorld = Slugify(venue.World);

                var url = $"https://xivrolladeck.com/venue/{slugName}-{slugWorld}";
                Dalamud.Utility.Util.OpenLink(url);
            })),


            (FontAwesomeIcon.Star, "Untrack Venue", new Action(() =>
            {
                _favorites.ToggleVenue(venue);
            }))
        );
    }

    private static string Slugify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var slug = input.Trim().ToLowerInvariant();

        // Replace spaces with hyphens
        slug = slug.Replace(" ", "-");

        // Remove characters that aren't letters, numbers, or hyphens
        slug = System.Text.RegularExpressions.Regex.Replace(slug, "[^a-z0-9-]", "");

        return slug;
    }


}
