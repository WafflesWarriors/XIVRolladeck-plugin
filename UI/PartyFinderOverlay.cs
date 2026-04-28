using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.Textures;
using FFXIVClientStructs.FFXIV.Component.GUI;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

/// <summary>
/// Draws a Rolladeck logo on each parsed Party Finder row in the game's LookingForGroup window.
/// Clicking the logo opens the plugin window to the appropriate tab.
/// </summary>
public class PartyFinderOverlay
{
    private const string LogoUrl  = "https://xivrolladeck.com/images/XIVRolladeckLogo.png";
    private const string LogoKey  = "__pf_overlay_logo__";
    private const float  LogoSize = 22f;

    private readonly ImageCacheService _images;
    private readonly MainWindow        _mainWindow;

    private int          _dbgFrame;
    private List<string> _dbgNodes = new();

    // Icon hit boxes rebuilt each frame by WalkTree (screen-space coords + listing).
    // Drawn and clicked via per-icon transparent ImGui windows on the NEXT frame,
    // giving a 1-frame lag that's invisible since PF rows are stable between frames.
    private readonly List<(Vector2 PMin, Vector2 PMax, EnrichedPFListing Listing)> _hitBoxes = new();

    public PartyFinderOverlay(ImageCacheService images, MainWindow mainWindow)
    {
        _images     = images;
        _mainWindow = mainWindow;
    }

    public unsafe void Draw(IReadOnlyCollection<EnrichedPFListing> listings)
    {
        bool dbg = (++_dbgFrame % 300) == 1;

        var addon = Plugin.GameGui.GetAddonByName("LookingForGroup", 1);
        if (dbg) Plugin.Log.Warning($"[PFOverlay] frame={_dbgFrame} addonNull={addon.IsNull} addonVisible={addon.IsVisible} listings={listings.Count}");
        if (addon.IsNull || !addon.IsVisible)
        {
            _hitBoxes.Clear();
            return;
        }

        var atk = (AtkUnitBase*)(nint)addon;
        if (atk == null || !atk->IsVisible || atk->RootNode == null) return;

        _images.QueueLoad(LogoUrl, LogoKey);
        var logoTex   = _images.GetCached(LogoKey) as ISharedImmediateTexture;
        bool logoLoaded = logoTex != null;

        var byDesc = new Dictionary<string, EnrichedPFListing>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in listings)
        {
            var key = StripControl(l.Description);
            if (!string.IsNullOrEmpty(key))
                byDesc.TryAdd(key, l);
        }

        if (dbg) Plugin.Log.Warning($"[PFOverlay] listings={listings.Count} byDesc={byDesc.Count} logoLoaded={logoLoaded}");
        if (!logoLoaded || byDesc.Count == 0) return;

        var   logoWrap = logoTex!.GetWrapOrEmpty();
        float addonX   = addon.X;
        float addonY   = addon.Y;
        float scale    = atk->Scale;
        float addonH   = atk->RootNode->Height * scale;

        if (dbg) Plugin.Log.Warning(
            $"[PFOverlay] addon=({addonX:F0},{addonY:F0}) scale={scale:F3} " +
            $"rootXY=({atk->RootNode->X:F0},{atk->RootNode->Y:F0}) addonH={addonH:F0}");

        // ── Draw icons + capture input ─────────────────────────────────────────
        // Each icon gets its own tiny (22×22) transparent ImGui window so that
        // InvisibleButton fires on click without blocking the rest of the PF window.
        var fgDrawList = ImGui.GetForegroundDrawList();
        EnrichedPFListing? hoveredListing = null;
        Vector2            tooltipPos     = default;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);

        foreach (var (pMin, pMax, listing) in _hitBoxes)
        {
            ImGui.SetNextWindowPos(pMin);
            ImGui.SetNextWindowSize(pMax - pMin);
            ImGui.SetNextWindowBgAlpha(0f);
            ImGui.Begin($"##rd_icon_{listing.ListingId}",
                ImGuiWindowFlags.NoDecoration      | ImGuiWindowFlags.NoMove             |
                ImGuiWindowFlags.NoSavedSettings   | ImGuiWindowFlags.NoBringToFrontOnFocus |
                ImGuiWindowFlags.NoNav             | ImGuiWindowFlags.NoScrollbar          |
                ImGuiWindowFlags.NoScrollWithMouse);

            bool clicked = ImGui.InvisibleButton("##btn", pMax - pMin);
            bool hovered = ImGui.IsItemHovered();

            fgDrawList.AddImage(logoWrap.Handle, pMin, pMax,
                Vector2.Zero, Vector2.One,
                hovered ? 0xFFFFFFFF : 0xBBFFFFFF);

            if (clicked) HandleClick(listing);
            if (hovered)
            {
                hoveredListing = listing;
                tooltipPos     = ImGui.GetMousePos() + new Vector2(14f, 8f);
            }

            ImGui.End();
        }

        ImGui.PopStyleVar(2);

        // ── Rebuild hit boxes for next frame ───────────────────────────────────
        _hitBoxes.Clear();
        if (dbg) _dbgNodes.Clear();

        // Root node X/Y = absolute screen coords (mirrors addonX/Y for LookingForGroup).
        // Start at root's children so we don't double-count the root's position.
        if (atk->RootNode->ChildNode != null)
            WalkTree(atk->RootNode->ChildNode, addonX, addonY, scale, addonX, addonY,
                     0f, 0f, byDesc, depth: 0, dbg: dbg);

        // Drop any ghost rows that are scrolled outside the visible addon area
        _hitBoxes.RemoveAll(h => h.PMin.Y < addonY || h.PMax.Y > addonY + addonH);

        if (dbg)
            Plugin.Log.Warning($"[PFOverlay] text nodes ({_dbgNodes.Count}): {string.Join(" | ", _dbgNodes.Take(8))} | hitBoxes={_hitBoxes.Count}");

        // ── Tooltip ────────────────────────────────────────────────────────────
        if (hoveredListing != null)
        {
            string tabName = hoveredListing.HasRolladeckMatch && hoveredListing.IsOpenNow
                ? "Open Venues" : "Party Finder";

            ImGui.SetNextWindowPos(tooltipPos);
            ImGui.SetNextWindowBgAlpha(0.9f);
            ImGui.Begin("##rd_pf_tip",
                ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize |
                ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove |
                ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings |
                ImGuiWindowFlags.NoBringToFrontOnFocus);
            ImGui.Text($"View in XIV Rolladeck  →  {tabName}");
            ImGui.End();
        }
    }

    // ── Visual-tree walker ─────────────────────────────────────────────────────
    //
    // accumX/Y = screen-space position of the parent of the nodes being walked.
    // rowBaseY/rowH = bounding box of the outermost enclosing component node,
    //   used to vertically center the icon in the full row height rather than
    //   just the text node height.

    private unsafe void WalkTree(
        AtkResNode* start,
        float addonX, float addonY, float scale,
        float accumX, float accumY,
        float rowBaseY, float rowH,
        Dictionary<string, EnrichedPFListing> byDesc,
        int depth, bool dbg = false)
    {
        if (depth > 24) return;

        for (var cur = start; cur != null; cur = cur->PrevSiblingNode)
        {
            if (!cur->IsVisible()) continue;

            float curX = accumX + cur->X * scale;
            float curY = accumY + cur->Y * scale;

            // ── Text node ──────────────────────────────────────────────────────
            if (cur->Type == NodeType.Text)
            {
                var text = StripControl(ReadNodeText((AtkTextNode*)cur));
                if (dbg && !string.IsNullOrEmpty(text) && text.Length >= 15)
                    _dbgNodes.Add($"\"{text[..Math.Min(40, text.Length)]}\"");

                if (!string.IsNullOrEmpty(text) && byDesc.TryGetValue(text, out var listing))
                {
                    // Center icon vertically in the enclosing row component.
                    // Fall back to text node height when no component was encountered yet.
                    float sh    = rowH > 0f ? rowH    : cur->Height * scale;
                    float baseY = rowH > 0f ? rowBaseY : curY;
                    float logoX = addonX + 8f;
                    float logoY = baseY + (sh - LogoSize) * 0.5f;

                    // Deduplicate: one icon per unique listing
                    bool already = false;
                    foreach (var h in _hitBoxes)
                        if (h.Listing.ListingId == listing.ListingId) { already = true; break; }

                    if (!already)
                    {
                        var pMin = new Vector2(logoX, logoY);
                        var pMax = pMin + new Vector2(LogoSize, LogoSize);
                        _hitBoxes.Add((pMin, pMax, listing));
                        if (dbg) Plugin.Log.Warning(
                            $"[PFOverlay] HIT ({logoX:F0},{logoY:F0}) rowBase={baseY:F0} rowH={sh:F0} for '{text[..Math.Min(30, text.Length)]}'");
                    }
                }
                continue; // text nodes have no children
            }

            // ── Component node: descend into internal tree ────────────────────
            if ((uint)cur->Type >= 1000u)
            {
                var comp = (AtkComponentNode*)cur;
                if (comp->Component != null)
                {
                    var internalRoot = comp->Component->UldManager.RootNode;
                    if (internalRoot != null)
                    {
                        // Record the outermost component as the row bounding box
                        float newRowBaseY = rowH == 0f ? curY : rowBaseY;
                        float newRowH     = rowH == 0f ? cur->Height * scale : rowH;
                        WalkTree(internalRoot, addonX, addonY, scale, curX, curY,
                                 newRowBaseY, newRowH, byDesc, depth + 1, dbg);
                    }
                }
                continue; // don't also walk ChildNode — it's the same internal tree
            }

            // ── Regular node: descend into visual children ─────────────────────
            if (cur->ChildNode != null)
                WalkTree(cur->ChildNode, addonX, addonY, scale, curX, curY,
                         rowBaseY, rowH, byDesc, depth + 1, dbg);
        }
    }

    private void HandleClick(EnrichedPFListing listing)
    {
        _mainWindow.IsOpen = true;
        _mainWindow.RequestTabSwitch(
            listing.HasRolladeckMatch && listing.IsOpenNow
                ? TabTarget.OpenVenues
                : TabTarget.PartyFinder);
    }

    // ── Node helpers ────────────────────────────────────────────────────────────

    private static unsafe string? ReadNodeText(AtkTextNode* node)
    {
        try
        {
            if (node == null) return null;
            byte* raw = (byte*)node->NodeText.StringPtr;
            if (raw == null) return null;
            int len = 0;
            while (raw[len] != 0) len++;
            if (len == 0) return null;
            var bytes = new ReadOnlySpan<byte>(raw, len).ToArray();
            return SeString.Parse(bytes).TextValue.Trim();
        }
        catch { return null; }
    }

    private static string? StripControl(string? s) => s?.Trim();
}

/// <summary>Which plugin tab to switch to on logo click.</summary>
public enum TabTarget { PartyFinder, OpenVenues }
