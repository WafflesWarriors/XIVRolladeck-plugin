using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    private readonly Configuration _config;
    private readonly FavoritesManager _favorites;

    public DJCard(Configuration config, FavoritesManager favorites)
    {
        _config = config;
        _favorites = favorites;
    }

    public void Draw(LiveDJ dj)
    {
        DrawInternal(dj, true);
    }

    public void DrawTracked(LiveDJ dj, bool isOffline = false)
    {
        DrawInternal(dj, false, isOffline);
    }

    private void DrawInternal(LiveDJ dj, bool showFullActions, bool isOffline = false)
    {
        BeginCard();

        if (isOffline)
        {
            DrawOfflineDjCard(dj);
            EndCard();
            return;
        }

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);

        if (_config.ShowViewerCount && dj.ViewerCount > 0)
            ImGui.TextDisabled($"{dj.ViewerCount} viewers");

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
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() =>
                    ImGui.SetClipboardText(dj.Address ?? string.Empty)
                )),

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
                    var username = ExtractTwitchUsername(dj.TwitchUrl);
                    if (string.IsNullOrEmpty(username))
                        return;

                    var url = _config.UseRolladeckWatchPage
                        ? $"https://xivrolladeck.com/?watch={username}"
                        : $"https://www.twitch.tv/{username}";

                    Dalamud.Utility.Util.OpenLink(url);
                })),

                (FontAwesomeIcon.Star, trackedLabel, new Action(() =>
                {
                    _favorites.ToggleDj(dj);
                })),

                (FontAwesomeIcon.AddressBook, "Save", new Action(() =>
                {
                    if (CheckEntryData(dj))
                    {
                        if (!Plugin.Lifestream.TryAddAddressBookEntry(
                                dj.World ?? string.Empty,
                                dj.District ?? string.Empty,
                                dj.Ward ?? string.Empty,
                                dj.Plot ?? string.Empty,
                                false,
                                false,
                                dj.VenueName))
                        {
                            Plugin.Log.Warning($"Failed to add Lifestream address book entry for '{dj.VenueName}'");
                            return;
                        }

                        Plugin.DalamudNotifications.AddNotification(
                            new Dalamud.Interface.ImGuiNotification.Notification
                            {
                                Title = "XIV Rolladeck",
                                Content = $"Created address book entry for {dj.VenueName ?? dj.DjName}",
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
                $"tracked_dj_{dj.DjName}_{dj.Address}",
                (FontAwesomeIcon.Copy, "Copy Address", new Action(() =>
                    ImGui.SetClipboardText(dj.Address ?? string.Empty)
                )),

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

    private bool CheckEntryData(LiveDJ dj)
    {
    if (string.IsNullOrWhiteSpace(dj.World) ||
    string.IsNullOrWhiteSpace(dj.District) ||
    string.IsNullOrWhiteSpace(dj.Ward) ||
    string.IsNullOrWhiteSpace(dj.Plot))
    {
        Plugin.Log.Warning($"Insufficient data to create address book entry for DJ '{dj.DjName}'");
        Plugin.DalamudNotifications.AddNotification(
        new Dalamud.Interface.ImGuiNotification.Notification
        {
            Title = "XIV Rolladeck",
            Content = $"Cannot create address book entry for {dj.VenueName ?? dj.DjName} due to missing world/district/ward/plot information.",
            Type = Dalamud.Interface.ImGuiNotification.NotificationType.Error
        }
            );
            return false;
        }
    
        return true;
    }

    private void DrawOfflineDjCard(LiveDJ dj)
    {
        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);
        ImGui.TextColored(new Vector4(1f, 0.1f, 0.1f, 1f), $"● Offline");
        ImGui.Spacing();

        DrawActionBar(
            $"offline_dj_{dj.DjName}",
            (FontAwesomeIcon.ExternalLinkAlt, "Open Stream", new Action(() =>
            {
                var username = ExtractTwitchUsername(dj.TwitchUrl);
                if (!string.IsNullOrEmpty(username))
                {
                    var slugDjName = Slugify(dj.DjName);
                    var url = _config.UseRolladeckWatchPage
                        ? $"https://xivrolladeck.com/dj/{slugDjName}"
                        : $"https://www.twitch.tv/{username}";

                    Dalamud.Utility.Util.OpenLink(url);
                }
            })),

            (FontAwesomeIcon.Star, "Untrack DJ", new Action(() =>
            {
                _favorites.ToggleDj(dj);
            }))
        );
    }

    private static string Slugify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var slug = input.Trim().ToLowerInvariant();
        slug = slug.Replace(" ", "-");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, "[^a-z0-9-]", "");
        return slug;
    }


}
