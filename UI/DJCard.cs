using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;


namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    private readonly Configuration _config;
    private readonly FavoritesManager _favorites;
    private readonly AvatarService _avatars;
    private readonly RefreshController _refresh;



    public DJCard(Configuration config, FavoritesManager favorites, AvatarService avatars, RefreshController refresh)
    {
        _config = config;
        _favorites = favorites;
        _avatars = avatars;
        _refresh = refresh;
    }

    private void DrawAvatar(string url, string key, bool isLive, bool isSaved, bool isSavedVenue, bool isSavedTab)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        var tex = _avatars.GetCached(key);
        if (tex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null)
            {
                DrawCircularImage(wrap.Handle, 42f, isLive, isSaved, isSavedVenue, isSavedTab);
            }
            return;
        }

        // Not loaded yet: queue background load
        _avatars.QueueLoad(url, key);
    }

    private void DrawCircularImage(ImTextureID texture, float size, bool isLive, bool isSaved, bool isSavedVenue, bool isSavedTab)
    {
        var pos = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        float radius = size / 2f;

        // ---------------------------
        // OFFLINE VISUAL TREATMENT
        // ---------------------------
        Vector4 tint = new(1, 1, 1, 1);

        if (!isLive)
        {
            // grayscale conversion weights
            const float r = 0.33f;
            const float g = 0.33f;
            const float b = 0.33f;

            // grayscale tint (ImGui multiplies this per‑pixel)
            tint = new Vector4(r, g, b, 1f);

            // darken by 20%
            tint *= 0.8f;
        }

        // ---------------------------
        // DRAW AVATAR (rounded mask)
        // ---------------------------
        drawList.AddImageRounded(
            texture,
            pos,
            new Vector2(pos.X + size, pos.Y + size),
            new Vector2(0, 0),
            new Vector2(1, 1),
            ImGui.GetColorU32(tint), // <- use tint here
            radius
        );

        // ---------------------------
        // OFFLINE OVERLAY (on top)
        // ---------------------------
        if (!isLive)
        {
            drawList.AddRectFilled(
                pos,
                new Vector2(pos.X + size, pos.Y + size),
                ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.25f)),
                radius
            );
        }

        // ---------------------------
        // BORDER (live pulse or static)
        // ---------------------------
        float borderThickness = 2f;
        uint borderColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.5f));

        if (isLive)
        {
            float t = (float)ImGui.GetTime();
            float pulse = (float)(0.5f + 0.5f * Math.Sin(t * 3f)); // 0 → 1 → 0

            borderThickness = 2f + pulse * 1f;
            if (isSavedTab)
            {
                // RED on Saved DJs tab
                borderColor = ImGui.GetColorU32(new Vector4(
                    0.9f + pulse * 0.1f,
                    0.2f + pulse * 0.2f,
                    0.2f + pulse * 0.2f,
                    0.6f + pulse * 0.3f
                ));
            }
            else if (isSaved)
            {
                // YELLOW pulse
                borderColor = ImGui.GetColorU32(new Vector4(
                                1.0f,
                                0.9f + pulse * 0.1f,
                                0.2f,
                                0.7f + pulse * 0.3f
                            ));
            }
            else if (isSavedVenue)
            {
                // PURPLE pulse
                borderColor = ImGui.GetColorU32(new Vector4(
                    0.75f + pulse * 0.15f,   // R
                    0.2f + pulse * 0.1f,     // G
                    1.0f,                    // B
                    0.7f + pulse * 0.3f      // A
                ));
            }

        }

        drawList.AddCircle(
            new Vector2(pos.X + radius, pos.Y + radius),
            radius,
            borderColor,
            64,
            borderThickness
        );

        ImGui.SetCursorScreenPos(new Vector2(pos.X + size + 6f, pos.Y + 10f));
    }


    public void Draw(LiveDJ dj)
    {
        DrawInternal(dj, true, false, false);
    }

    public void DrawTracked(LiveDJ dj, bool isOffline = false)
    {
        DrawInternal(dj, false, isOffline, true);
    }

    private void DrawInternal(LiveDJ dj, bool showFullActions, bool isOffline = false, bool isSavedTab = false)
    {
        BeginCard();

        if (isOffline)
        {
            DrawOfflineDjCard(dj);
            EndCard();
            return;
        }

        // Use a stable key (e.g. DJ name + avatar URL)
        var avatarKey = $"{dj.DjName}_{dj.AvatarSmall}";
        bool isLive = _refresh.CurrentDJs.Any(live => live.DjName == dj.DjName);
        bool isSaved = _favorites.IsTracked(dj);
        bool isSavedVenue = false;
        
        if (!string.IsNullOrEmpty(dj.VenueName))
        {
            var djVenue = new Venue
            {
                Name = dj.VenueName ?? "(Unnamed Venue)",
                RawAddress = dj.Address ?? "",
                Dj = dj
            };
            // Parse Ward
            if (int.TryParse(dj.Ward, out var ward))
                djVenue.Ward = ward;

            // Parse Plot
            if (int.TryParse(dj.Plot, out var plot))
                djVenue.Plot = plot;

            // Parse Zone (HousingZone enum)
            if (Enum.TryParse<HousingZone>(dj.District ?? "", true, out var zone))
                djVenue.Zone = zone;


            var djVenueKey = _favorites.GetVenueKey(djVenue);
            isSavedVenue = _favorites.SavedVenueCache.Values
                .Any(v => _favorites.GetVenueKey(v) == djVenueKey);
        }

        DrawAvatar(dj.AvatarSmall, avatarKey, isLive, isSaved, isSavedVenue, isSavedTab);

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);
        
        if (isSaved)
        {
            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.TextColored(new Vector4(1f, 0.85f, 0.2f, 1f), FontAwesomeIcon.Star.ToIconString());
            ImGui.PopFont();
        }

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

                (FontAwesomeIcon.ExternalLinkAlt, "Watch DJ", new Action(() =>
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
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 0.8f));      // dim text
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.2f, 0.2f, 0.2f, 0.8f)); // dim buttons
        ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(0f, 0f, 0f, 0.25f));  // darker card bg

        var avatarKey = $"{dj.DjName}_{dj.AvatarSmall}";
        DrawAvatar(dj.AvatarSmall, avatarKey, false, true, false, true);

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
        ImGui.PopStyleColor(3);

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
