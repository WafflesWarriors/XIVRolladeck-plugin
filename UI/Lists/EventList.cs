using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI.Lists;

/// <summary>Dense table of events: "Happening now" first, then "Coming up" by start time.</summary>
internal sealed class EventList
{
    private readonly Configuration     _config;
    private readonly ImageCacheService _images;
    private readonly RowActions        _actions;
    private readonly RowScope          _row = new();

    public EventList(Configuration config, ImageCacheService images, RowActions actions)
    {
        _config  = config;
        _images  = images;
        _actions = actions;
    }

    public void Draw(IReadOnlyList<RolladeckEvent> events, IReadOnlyList<LiveDJ> liveDjs)
    {
        var sorted = events
            .OrderByDescending(e => e.IsActiveNow)
            .ThenBy(e => e.StartDate, StringComparer.Ordinal)
            .ToList();
        var now   = sorted.Where(e => e.IsActiveNow).ToList();
        var later = sorted.Where(e => !e.IsActiveNow).ToList();

        float avail     = ImGui.GetContentRegionAvail().X;
        bool  showVenue = avail >= Ui.Scale(380f);
        bool  showWorld = avail >= Ui.Scale(520f);
        bool  showAddr  = avail >= Ui.Scale(450f);

        float h        = ImGui.GetFrameHeight();
        float btnGap   = Ui.Scale(2f);
        float whenW    = ImGui.CalcTextSize("Wed 12:00 PM").X + Ui.Scale(14f);
        float actionsW = 4 * h + 3 * btnGap + Ui.Scale(10f);

        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY |
                    ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings;
        using var table = ImRaii.Table("##events", 6, flags, ImGui.GetContentRegionAvail());
        if (!table) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("When",      ImGuiTableColumnFlags.WidthFixed, whenW);
        ImGui.TableSetupColumn("Event",     ImGuiTableColumnFlags.WidthStretch, 2.4f);
        ImGui.TableSetupColumn("Venue",     ImGuiTableColumnFlags.WidthStretch, 1.6f);
        ImGui.TableSetupColumn("Address",   ImGuiTableColumnFlags.WidthStretch, 1.8f);
        ImGui.TableSetupColumn("World",     ImGuiTableColumnFlags.WidthStretch, 1.1f);
        ImGui.TableSetupColumn("##actions", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, actionsW);
        ImGui.TableSetColumnEnabled(2, showVenue);
        ImGui.TableSetColumnEnabled(3, showAddr);
        ImGui.TableSetColumnEnabled(4, showWorld);
        ImGui.TableHeadersRow();

        bool groups = now.Count > 0 && later.Count > 0;

        if (groups) Ui.GroupRow("Happening now", now.Count);
        for (int i = 0; i < now.Count; i++)
            DrawRow(now[i], liveDjs, i, showVenue, showAddr, showWorld, btnGap);

        if (groups) Ui.GroupRow("Coming up", later.Count);
        for (int i = 0; i < later.Count; i++)
            DrawRow(later[i], liveDjs, i + now.Count, showVenue, showAddr, showWorld, btnGap);
    }

    private void DrawRow(RolladeckEvent ev, IReadOnlyList<LiveDJ> liveDjs, int idx,
                         bool showVenue, bool showAddr, bool showWorld, float btnGap)
    {
        float rowH   = Ui.RowHeight;
        bool  active = ev.IsActiveNow;
        var   liveDj = FindCurrentDj(ev, liveDjs);

        ImGui.TableNextRow(ImGuiTableRowFlags.None, rowH);
        ImGui.PushID($"{ev.Id}|{idx}");

        // ── col 0: when (full-row selectable underneath) ────────────────────────
        ImGui.TableSetColumnIndex(0);
        _row.Begin(rowH);
        if (_row.BeginContext()) { DrawContext(ev, liveDj); ImGui.EndPopup(); }
        _row.ReturnToCell();
        DrawWhen(ev, active, rowH);

        // ── col 1: logo + name + badges ─────────────────────────────────────────
        ImGui.TableSetColumnIndex(1);
        var logoKey = $"eventlogo_{ev.Id}_{ev.VenueLogoUrl}";
        float logo = rowH - Ui.Scale(6f);
        float y0 = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(y0 + (rowH - logo) * 0.5f);
        Ui.Logo(_images.GetLogoOrFallback(ev.VenueLogoUrl, logoKey), logo, !active);
        ImGui.SameLine(0, Ui.Scale(6f));
        ImGui.SetCursorPosY(y0 + (rowH - ImGui.GetTextLineHeight()) * 0.5f);

        int   badgeCount = (ev.IsOfficial ? 1 : 0) + (ev.IsFeatured ? 1 : 0) + (ev.IsCharity ? 1 : 0);
        float badgeW     = badgeCount * (ImGui.GetTextLineHeight() + Ui.Scale(4f));
        ImGui.TextColored(active ? Ui.Text : Ui.TextDim,
            Ui.Truncate(ev.Name, ImGui.GetContentRegionAvail().X - badgeW));
        DrawBadges(ev);

        // ── col 2: venue ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(2);
        if (showVenue) Ui.TextCell(ev.VenueName ?? "", Ui.TextDim, rowH);

        // ── col 3: address ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(3);
        if (showAddr) Ui.TextCell(ev.FormattedAddress ?? "—", Ui.TextDim, rowH);

        // ── col 4: world ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(4);
        if (showWorld) Ui.TextCell(WorldText(ev), Ui.TextDim, rowH);

        // ── col 5: actions ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(5);
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        bool   hasLoc    = _actions.HasLocation(ev);
        string? noLoc    = hasLoc ? null : "No housing address";
        if (_row.Button(FontAwesomeIcon.Copy, "copy", "Copy address", disabledReason: noLoc))
            _actions.CopyAddress(ev);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.ArrowRight, "go", "Go to event",
                disabledReason: noLoc ?? _actions.LifestreamReason))
            _actions.GoToEvent(ev);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.ExternalLinkAlt, "dj", "Open current DJ",
                disabledReason: liveDj == null ? "No DJ from this event is live right now" : null))
            _actions.OpenCurrentDj(liveDj!);
        ImGui.SameLine(0, btnGap);
        DrawReminderButton(ev, active);

        if (_row.Clicked && !_row.ButtonHovered) _actions.OpenLink("https://xivrolladeck.com");
        if (_row.ShowTooltip) DrawTooltip(ev, liveDjs);

        ImGui.PopID();
    }

    private void DrawWhen(RolladeckEvent ev, bool active, float rowH)
    {
        Ui.CenterInRow(rowH, ImGui.GetTextLineHeight());
        if (active)
        {
            ImGui.TextColored(Ui.Green, "● Now");
            return;
        }
        if (!DateTime.TryParse(ev.StartDate, out var start))
        {
            ImGui.TextColored(Ui.TextFaint, "—");
            return;
        }
        var local = start.ToLocalTime();
        ImGui.TextColored(Ui.TextDim, ev.IsLaterToday ? $"{local:h:mm tt}" : $"{local:ddd h:mm tt}");
    }

    private void DrawBadges(RolladeckEvent ev)
    {
        void Badge(FontAwesomeIcon icon, Vector4 color, string tip)
        {
            ImGui.SameLine(0, Ui.Scale(4f));
            Ui.IconText(icon, color);
            if (ImGui.IsItemHovered()) Ui.Tooltip(tip);
            _row.Claim();
        }
        if (ev.IsOfficial) Badge(FontAwesomeIcon.CheckCircle, Ui.Blue,  "Official Rolladeck event");
        if (ev.IsFeatured) Badge(FontAwesomeIcon.Star,        Ui.Gold,  "Featured event");
        if (ev.IsCharity)  Badge(FontAwesomeIcon.Heart,       Ui.Green, string.IsNullOrWhiteSpace(ev.CharityInfo) ? "Charity event" : $"Charity: {ev.CharityInfo}");
    }

    private void DrawReminderButton(RolladeckEvent ev, bool active)
    {
        bool upcoming = !active && !string.IsNullOrEmpty(ev.Id) &&
                        DateTime.TryParse(ev.StartDate, out var s) && s.ToUniversalTime() > DateTime.UtcNow;
        bool reminded = _actions.HasReminder(ev);
        if (_row.Button(reminded ? FontAwesomeIcon.BellSlash : FontAwesomeIcon.Bell, "remind",
                reminded ? "Cancel reminder" : "Remind me ~15 min before it starts",
                reminded ? Ui.Accent : null,
                upcoming ? null : (active ? "Already started" : "Can't set a reminder")))
            _actions.ToggleReminder(ev);
    }

    private static string WorldText(RolladeckEvent ev)
    {
        if (string.IsNullOrEmpty(ev.Server)) return ev.DataCenter ?? "";
        return string.IsNullOrEmpty(ev.DataCenter) ? ev.Server! : $"{ev.Server} ({ev.DataCenter})";
    }

    private void DrawTooltip(RolladeckEvent ev, IReadOnlyList<LiveDJ> liveDjs)
    {
        // Banners are only fetched once someone actually hovers a row.
        var bannerKey = $"eventbanner_{ev.Id}_{ev.BannerUrl}";
        if (!string.IsNullOrWhiteSpace(ev.BannerUrl)) _images.QueueLoad(ev.BannerUrl!, bannerKey);

        using var tt   = ImRaii.Tooltip();
        float w = Ui.Scale(340f);
        using var wrap = ImRaii.TextWrapPos(w);

        Ui.TooltipImage(_images.GetCached(bannerKey) ?? _images.GetFallbackBanner(), w);

        ImGui.TextColored(Ui.Accent, ev.Name);
        if (ev.IsActiveNow) ImGui.TextColored(Ui.Green, "● Happening now");
        else if (DateTime.TryParse(ev.StartDate, out var start)) Ui.Dim($"Starts {start.ToLocalTime():ddd h:mm tt}");

        if (!string.IsNullOrEmpty(ev.VenueName))        Ui.Dim($"Venue: {ev.VenueName}");
        if (!string.IsNullOrEmpty(ev.FormattedAddress)) Ui.Dim($"Address: {ev.FormattedAddress}");
        if (!string.IsNullOrEmpty(ev.DataCenter) || !string.IsNullOrEmpty(ev.Server))
            Ui.Dim($"DC: {ev.DataCenter} | {ev.Server}");

        if (!string.IsNullOrWhiteSpace(ev.Description))
        {
            ImGui.Spacing();
            var d = ev.Description!.Trim();
            ImGui.TextUnformatted(d.Length > 320 ? d[..320].TrimEnd() + "…" : d);
        }

        if (ev.Lineup.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextColored(Ui.Accent, "Lineup");
            foreach (var entry in ev.Lineup.Take(12))
            {
                bool live  = IsLiveDuringSlot(entry, liveDjs);
                var  line  = string.IsNullOrWhiteSpace(entry.TimeSlot) ? entry.DjName : $"{entry.DjName}  ·  {entry.TimeSlot}";
                ImGui.TextColored(live ? Ui.Green : Ui.TextDim, (live ? "● " : "  ") + line);
            }
            if (ev.Lineup.Count > 12) Ui.Dim($"  +{ev.Lineup.Count - 12} more");
        }

        ImGui.Spacing();
        ImGui.TextColored(Ui.TextFaint, "Click to open Rolladeck · right-click for more");
    }

    private void DrawContext(RolladeckEvent ev, LiveDJ? liveDj)
    {
        ImGui.TextColored(Ui.Accent, ev.Name);
        ImGui.Separator();
        bool hasLoc = _actions.HasLocation(ev);
        if (ImGui.MenuItem("Copy Address", "", false, hasLoc)) _actions.CopyAddress(ev);
        if (ImGui.MenuItem("Go to Event", "", false, hasLoc && _actions.LifestreamAvailable)) _actions.GoToEvent(ev);
        if (ImGui.MenuItem("Open Current DJ", "", false, liveDj != null)) _actions.OpenCurrentDj(liveDj!);
        ImGui.Separator();
        bool reminded = _actions.HasReminder(ev);
        if (ImGui.MenuItem(reminded ? "Cancel Reminder" : "Remind Me")) _actions.ToggleReminder(ev);
        if (ImGui.MenuItem("Open Rolladeck")) _actions.OpenLink("https://xivrolladeck.com");
    }

    /// <summary>The live DJ that a lineup entry refers to (by Rolladeck ID, else by name), if any.</summary>
    private static LiveDJ? MatchLive(EventLineupEntry entry, IReadOnlyList<LiveDJ> liveDjs) =>
        liveDjs.FirstOrDefault(d =>
            (entry.DjId != null && d.DjId != null &&
             string.Equals(d.DjId.Replace("dj-", ""), entry.DjId.Replace("dj-", ""), StringComparison.OrdinalIgnoreCase))
            || string.Equals(d.DjName, entry.DjName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Is "now" inside this entry's time slot? An entry with no slot counts as always in.</summary>
    private static bool InSlot(EventLineupEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.TimeSlot)) return true;

        var parts = entry.TimeSlot.Split(new[] { '–', '-' }, 2, StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;

        if (DateTime.TryParse(parts[0], out var slotStart) && DateTime.TryParse(parts[1], out var slotEnd))
        {
            var now = DateTime.Now;
            slotStart = DateTime.Today.Add(slotStart.TimeOfDay);
            slotEnd   = DateTime.Today.Add(slotEnd.TimeOfDay);
            if (slotEnd < slotStart) slotEnd = slotEnd.AddDays(1);
            return now >= slotStart && now <= slotEnd;
        }
        return false;
    }

    private static bool IsLiveDuringSlot(EventLineupEntry entry, IReadOnlyList<LiveDJ> liveDjs) =>
        MatchLive(entry, liveDjs) != null && InSlot(entry);

    /// <summary>
    /// The DJ currently playing this event. The live API is supposed to tag the DJ with the event's
    /// ID, but it often doesn't (even when the DJ is standing on the event's exact plot), so rely on
    /// the same evidence the lineup tooltip uses and fall back to an exact-address match:
    ///   1. a live DJ tagged with this event's ID;
    ///   2. a lineup entry that is live and inside its time slot;
    ///   3. while the event is on, a live DJ at the event's exact world / district / ward / plot.
    /// A whole-division event ("sub"/"main") has no single plot, so it is never matched by address —
    /// every venue in that ward would otherwise look like part of the event.
    /// </summary>
    private static LiveDJ? FindCurrentDj(RolladeckEvent ev, IReadOnlyList<LiveDJ> liveDjs)
    {
        if (!string.IsNullOrEmpty(ev.Id))
        {
            var tagged = liveDjs.FirstOrDefault(d => d.EventId == ev.Id);
            if (tagged != null) return tagged;
        }

        foreach (var entry in ev.Lineup)
        {
            var live = MatchLive(entry, liveDjs);
            if (live != null && InSlot(entry)) return live;
        }

        if (ev.IsActiveNow && ev.Plot != null && ev.Ward != null)
        {
            return liveDjs.FirstOrDefault(d =>
                d.Plot == ev.Plot && d.Ward == ev.Ward &&
                string.Equals(d.World,    ev.Server,   StringComparison.OrdinalIgnoreCase) &&
                string.Equals(d.District, ev.District, StringComparison.OrdinalIgnoreCase));
        }
        return null;
    }
}
