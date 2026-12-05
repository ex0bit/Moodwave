# Project: Moodwave
## Comprehensive Product Specifications & System Architecture

> Recovered from the Gemini chat "Music Moodwave App: Idea Validation" (about 5 months ago, summer 2026).
> Lightly cleaned (citation markers removed); content otherwise as Gemini wrote it.
> This is the full version that `moodwave.MD` is a short summary of.
>
> **Revised 29 Nov 2026** after the stress tests in `eeek/` (original: `archive/product-spec-gemini-original.md`):
> - **No therapy or clinical claims.** "Escape hatch out of psychological feedback loops", "Custom Therapy Playlist" and "Psychoanalysis Report" are gone. Health-like claims invite medical-device questions, and they run against how people actually use sad music (for comfort and validation, not as something to be "disrupted"). The energy mix is now a user-triggered **"Eras in Reverse"** feature; the AI report is the **Sonic Breakdown** review.
> - **Streaming-service push deferred to v2.** v1 exports mixes on the device (M3U, tracklist, search links). Spotify has heavily restricted Web API access for new apps; check current terms before planning v2.
> - **Pricing fixed for payment fees:** minimum top-up $5, starter credits inside the $4.99 unlock, per-review price set after a model benchmark.
> - **Architecture:** device-first with a static registry and a stateless gateway; see `cloud-middle-layer.md`. The Splash is art; the River is the analytical view (`rendering-spec.md`).

This document synthesizes the core product concept, the multi-layered visual architecture, the ethical utility-driven monetization model, and the technical implementation roadmap for Moodwave.

---

## 1. Product Core & Problem Statement

### What It Is
Moodwave is an open-source, interactive web applet that maps a user's multi-decade life story through the emotional architecture of their listening history, transforming passive music data into a dynamic, autobiographical "emotional weather map".

### The Core Problem It Solves
Mainstream streaming algorithms suffer from "algorithmic fatigue": they keep serving more of whatever you played last, so a listening phase turns into a loop. Moodwave uses a user's entire listening history to show their sonic DNA across the years, and lets them deliberately revisit any other era of their own music, when and if they want to.

---

## 2. Visual Architecture: The "SPLASH!" Clock

While the app supports a traditional horizontal scrolling timeline for deep macro analysis, the primary user-acquisition engine and shareable asset is the radial SPLASH! clock. This format maps a full chronological year (or a multi-year era) onto a familiar 12-hour circular interface, turning raw data into custom generative art optimized for square social sharing (Discord, Instagram, Reddit).

### The Three-Layer Data Hierarchy
The radial layout maps time chronologically as a clock (e.g., 12 o'clock represents January, 6 o'clock represents July), shooting organic liquid "legs" outward from the dead center. The visual attributes of these legs correspond directly to the user's data:

*   **Primary Layer (The Core Leg):** The dominant, overarching mood state of that timeframe (e.g., a thick, solid inner vector). The color maps to the dominant mood archetype calculated from the V-E-T scores (`rendering-spec.md` §1).
*   **Secondary Layer (The Fringe):** The emotional transition, minor mood variance, or emerging sub-genres bleeding into the rotation. Visually rendered as an outer gradient glow or fluid border bleeding off the edges of the primary core.
*   **Tertiary Layer (The Splatter):** The statistical outliers. Rendered as detached, tiny circular droplets flying off the tips and sides of the main leg. These droplets capture erratic human impulses (such as a single weekend hyper-fixation on a completely out-of-character track) that deviate significantly from the baseline standard deviation of that period.

### Visual Depth Levels (Free vs. Paid Tiers)
*   **Free Tier (2x Visual Depth):** Generates a clean, beautifully stylized macro view. It renders smooth, aggregated monthly legs tracking major emotional shifts. Highly aesthetic, perfectly shareable, and complete with a subtle watermark to drive viral acquisition loops.
*   **Paid Tier (4x to 8x Visual Depth):** Unlocks deep-dive sub-segmentation. The radial clock face can be fractured down to weekly (4x) or high-resolution day-by-day (8x) vector lines. This captures micro-eras, sudden emotional recoveries, and dense, intricate structural patterns across the timeline.

---

## 3. System Features & Tier Separation

```
+-------------------------------------------------------------------+
|                           FREE TIER                               |
|  • Lifetime Dashboard Access       • 2x Monthly Radial "Splash"   |
|  • Macro Historical Timelines      • Viral Community Features     |
+-------------------------------------------------------------------+
|
v  [ $4.99 One-Time Lifetime Unlock ]
+-------------------------------------------------------------------+
|                         PREMIUM TIER                              |
|  • 4x/8x High-Res Visual Depth     • $0 Token "Eras in Reverse"    |
|  • Vector Poster Print Pipeline    • Starter AI review credits     |
+-------------------------------------------------------------------+
|
v  [ Prepaid AI ledger, min. $5 top-up ]
+-------------------------------------------------------------------+
|                     AI COMPUTE LEDGER                             |
|  • Micro-Era Isolation Reports     • Transparent Raw Server Utility|
+-------------------------------------------------------------------+
```

### The Free Tier
*   **The Macro Wave Diagram:** Full desktop access to the macro interactive timeline and historical scrolling.
*   **The 2x Splash Engine:** Unlimited generation of monthly-aggregated radial clock art with social watermarking.

### The Premium Tier ($4.99 One-Time Lifetime Unlock)
*   **Advanced Radial Density:** Toggles the display layout into ultra-granular 4x (weekly) and 8x (daily) generative resolutions.
*   **Starter Sonic Breakdown credits:** the unlock includes a bundle of AI reviews (e.g. 10) by the reviewer personas (`moodwave-ai-personas.md`): witty, candid, slightly roasting reviews of the listener's eras, never diagnoses. Reviews are stored on the device, so re-reading them is free.
*   **"Eras in Reverse" ($0 Token Cost):** a user-triggered mix. The user picks any past era (or asks for their own historical high-energy peaks) and Moodwave builds a mix from the tracks that defined it, entirely on the device, without an LLM. The app may *offer* it, but never pushes it and never frames it as a fix for a mood. v1 exports the mix as an M3U file, a copyable tracklist or search links; pushing playlists into Spotify or Apple Music via OAuth is deferred to v2.
*   **Physical Vector Pipeline:** High-resolution SVG/PDF generation paired with print-on-demand API integration, letting users order minimalist poster prints of their custom geometric music architecture.

---

## 4. Ethical Monetization & The "AI Compute Ledger"

To protect long-term financial health and prevent "token-bleed" from lifetime users querying the live LLM API repeatedly, the app avoids predatory practices (such as game-like tokens, subscriptions, or hidden fees) in favor of **Radical Infrastructure Transparency**.

**Fee reality (added 29 Nov 2026):** card processing costs roughly a fixed ~$0.25–0.30 plus a few percent per payment, so a $2.00 top-up loses ~15–18% before any review runs; app-store in-app purchases take 15–30%, and on iOS digital credits must be sold through Apple's in-app purchase. Hence a **$5 minimum top-up** and starter credits bundled into the $4.99 unlock, so most users never need the ledger at all. The per-review price below is a placeholder until the persona voices have been benchmarked on cheaper models: if a small model holds the voice, ~2¢ works; if a frontier model is needed, ~5¢ is more realistic.

### The 2-Cent Micro-Analysis Utility
Beyond the starter credits, users can use the timeline slider to zoom in and isolate highly specific custom micro-eras (e.g., "My 2022 Autumn") for focused reviews. Because every unique query requires a new, un-cached live LLM API call, these are powered by an on-demand utility ledger:

*   **The Price:** 2¢ per custom era request (placeholder; see fee reality above).
*   **The Split:**
    *   **1 Cent:** Coarse-allocated directly to the LLM API token bill (covering input data strings and output paragraph streaming, leaving a safe infrastructure buffer).
    *   **1 Cent:** Retained as a flat development and server maintenance margin.
*   **The User Interface:** Users load a small, explicit dollar amount (minimum $5.00, via the platform's in-app purchase on mobile or Stripe on the web) directly into their balance. The interface displays real cents (`$1.46 remaining`), completely eschewing abstract virtual currencies. Hovering over an isolation window displays a clear, transparent tooltip: `[ Estimated AI Cost: ~2¢ ]`.
*   **The Hard Cap:** Once the ledger reaches zero, requests stop. There are no surprise bills, recurring subscriptions, automatic top-ups, or overdraft risks, ensuring complete financial safety for younger demographics.

---

## 5. Technical Architecture & Data Mapping

```
+-------------------+       JSON Payload       +--------------------+
|  ListenBrainz API | -----------------------> | Moodwave on device |
|  or data exports  |                          | (C# / .NET Core)   |
+-------------------+                          +--------------------+
          |
          +---------------------------+---------------------------+
          |                           |                           |
          v (Polar Vector Mapping)    v (Pure Local Logic)        v (Transparent Utility)
+---------------------+   +-----------------------+   +------------------------+
| Frontend Rendering  |   |  Eras in Reverse      |   |     LLM API Engine     |
| (HTML5 Canvas / SVG)|   |  (M3U / tracklist)    |   | (2¢ Ledger Validation) |
+---------------------+   +-----------------------+   +------------------------+
          |                           |                           |
          v                           v                           v
[ 2x / 4x / 8x Splash Art ]  [ $0 Token, On-Device   ]   [ Cached Era Isolation ]
```

### Data Extraction Pipeline
1.  **Ingestion:** Lifetime listening history and timestamps come from **ListenBrainz** (open API, no key; it can import Spotify history) or from the user's own data exports (Spotify extended streaming history, Last.fm GDPR export). Last.fm's API has required Pro since 1 Dec 2026 and is no longer used (`listenbrainz-migration.md`).
2.  **Aggregation & Caching:** Raw tracks are normalized and grouped by time units (day, week, month) on the device. Mood scores come from the shared registry snapshot where possible (`cloud-middle-layer.md`).
3.  **The Emotional Indexing Engine:** The engine (`continuous-vet-parametrics.md`) references open Discogs genres and styles (CC0) matching the user's tracks, calibrated against crowd ratings (`crowd-rating.md`). Community tags were used only to develop the engine (research-only, not shipped). These tags are calculated against a standardized reference scale to assign coordinates for:
    *   **Valence:** Positivity vs. negativity.
    *   **Energy:** Kinetic intensity vs. stillness.
    *   **Texture:** Tactile (physically played: strings, skins, amps, breath) vs. ethereal (floating, spacious, synthetic).

### Frontend Rendering Engine
The **SPLASH!** graphic is calculated using standard polar coordinates where angle ($\theta$) maps to time, and radius ($r$) maps to listening volume.

```javascript
// Conceptual Math for Canvas Vector Generation
function drawMoodSplash(canvasContext, musicDataArray, visualDepthMode) {
    const centerX = canvasContext.width / 2;
    const centerY = canvasContext.height / 2;

    // Step-rate determines visual depth (Monthly = 12, Weekly = 52, Daily = 365)
    const totalSegments = musicDataArray.length;

    musicDataArray.forEach((segment, index) => {
        // Calculate exact chronological angle clock-wise
        const theta = (index * 2 * Math.PI) / totalSegments - (Math.PI / 2);

        // Radius scale maps to scrobble intensity
        const radius = Math.log(segment.scrobbleCount + 1) * kScaleFactor;

        // Render organic fluid path using bezier curves
        drawLiquidVector(canvasContext, centerX, centerY, theta, radius, segment.primaryColor, segment.secondaryColor);

        // Calculate statistical anomalies exceeding standard deviation for tertiary splatter
        if (segment.hasAnomalies) {
            segment.anomalies.forEach(anomaly => {
                drawSplatterDroplet(canvasContext, centerX, centerY, theta + anomaly.offsetAngle, radius * anomaly.distanceFactor);
            });
        }
    });
}
```

By offloading the visual generation to the client browser via lightweight HTML5 vector canvases and isolating the text processing to a transparently funded ledger, Moodwave operates at peak performance with negligible overhead, delivering an honest, sustainable, and viral software infrastructure.
