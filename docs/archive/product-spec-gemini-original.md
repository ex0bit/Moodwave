# Project: Moodwave
## Comprehensive Product Specifications & System Architecture

> Recovered from the Gemini chat "Music Moodwave App: Idea Validation" (about 5 months ago, summer 2026).
> Lightly cleaned (citation markers removed); content otherwise as Gemini wrote it.
> This is the full version that `moodwave.MD` is a short summary of.

This document synthesizes the core product concept, the multi-layered visual architecture, the ethical utility-driven monetization model, and the technical implementation roadmap for Moodwave.

---

## 1. Product Core & Problem Statement

### What It Is
Moodwave is an open-source, interactive web applet that maps a user's multi-decade life story through the emotional architecture of their listening history, transforming passive music data into a dynamic, autobiographical "emotional weather map".

### The Core Problem It Solves
Mainstream streaming algorithms suffer from "algorithmic fatigue". If a user slides into a depressive slump and starts listening to heavy, melancholic music, mainstream platforms lock them into an automated feedback loop, amplifying the sadness. Moodwave leverages a user's entire historical data footprint to understand their true sonic DNA and provide an intentional, nostalgic escape hatch out of psychological feedback loops.

---

## 2. Visual Architecture: The "SPLASH!" Clock

While the app supports a traditional horizontal scrolling timeline for deep macro analysis, the primary user-acquisition engine and shareable asset is the radial SPLASH! clock. This format maps a full chronological year (or a multi-year era) onto a familiar 12-hour circular interface, turning raw data into custom generative art optimized for square social sharing (Discord, Instagram, Reddit).

### The Three-Layer Data Hierarchy
The radial layout maps time chronologically as a clock (e.g., 12 o'clock represents January, 6 o'clock represents July), shooting organic liquid "legs" outward from the dead center. The visual attributes of these legs correspond directly to the user's data:

*   **Primary Layer (The Core Leg):** The dominant, overarching mood state of that timeframe (e.g., a thick, solid inner vector). The color maps to the primary psychological mood state calculated from valence and kinetic energy.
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
|  • 4x/8x High-Res Visual Depth     • $0 Token Custom Therapy Engine|
|  • Vector Poster Print Pipeline    • Initial Full-History AI Report|
+-------------------------------------------------------------------+
|
v  [ 2¢ Continuous Ledger Pay-per-use ]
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
*   **The Initial "Psychoanalysis Report":** A witty, candid, and slightly roasting AI-driven psychological evaluation analyzing the macro historical peaks and troughs to diagnose past emotional eras. (Capped at *one* initial generation, permanently cached in the database for free subsequent reading.)
*   **The "Custom Therapy Playlist" ($0 Token Cost):** An execution-based backend feature. When a real-time slump or specific emotional state is identified, the C#/.NET backend reverse-engineers the user's data to find historically proven, high-energy peaks. It then compiles and pushes these native tracks as an emergency playlist directly to the user's streaming account via OAuth (Spotify/Apple Music API) without calling an LLM or incurring token charges.
*   **Physical Vector Pipeline:** High-resolution SVG/PDF generation paired with print-on-demand API integration, letting users order minimalist poster prints of their custom geometric music architecture.

---

## 4. Ethical Monetization & The "AI Compute Ledger"

To protect long-term financial health and prevent "token-bleed" from lifetime users querying the live LLM API repeatedly, the app avoids predatory practices (such as game-like tokens, subscriptions, or hidden fees) in favor of **Radical Infrastructure Transparency**.

### The 2-Cent Micro-Analysis Utility
Beyond the initial cached lifetime report, users can use the timeline slider to zoom in and isolate highly specific custom micro-eras (e.g., "My 2022 Autumn Slump") for hyper-focused psychological evaluations. Because every unique query requires a new, un-cached live LLM API call, these are powered by an on-demand utility ledger:

*   **The Price:** 2¢ per custom era request.
*   **The Split:**
    *   **1 Cent:** Coarse-allocated directly to the LLM API token bill (covering input data strings and output paragraph streaming, leaving a safe infrastructure buffer).
    *   **1 Cent:** Retained as a flat development and server maintenance margin.
*   **The User Interface:** Users load a small, explicit dollar amount (e.g., a $2.00 deposit via Stripe or Apple Pay) directly into their balance. The interface displays real cents (`$1.46 remaining`), completely eschewing abstract virtual currencies. Hovering over an isolation window displays a clear, transparent tooltip: `[ Estimated AI Cost: ~2¢ ]`.
*   **The Hard Cap:** Once the ledger reaches zero, requests stop. There are no surprise bills, recurring subscriptions, automatic top-ups, or overdraft risks, ensuring complete financial safety for younger demographics.

---

## 5. Technical Architecture & Data Mapping

```
+-------------------+       JSON Payload       +--------------------+
|  Last.fm API      | -----------------------> | Moodwave Backend   |
|  (User Scrobbles) |                          | (C# / .NET Core)   |
+-------------------+                          +--------------------+
          |
          +---------------------------+---------------------------+
          |                           |                           |
          v (Polar Vector Mapping)    v (Pure Local Logic)        v (Transparent Utility)
+---------------------+   +-----------------------+   +------------------------+
| Frontend Rendering  |   |  Therapy Playlist     |   |     LLM API Engine     |
| (HTML5 Canvas / SVG)|   |  (Spotify/Apple OAuth)|   | (2¢ Ledger Validation) |
+---------------------+   +-----------------------+   +------------------------+
          |                           |                           |
          v                           v                           v
[ 2x / 4x / 8x Splash Art ]  [ $0 Token Escape Hatch ]   [ Cached Era Isolation ]
```

### Data Extraction Pipeline
1.  **Ingestion:** The system connects via the Last.fm API to securely parse lifetime scrobbles and chronological timestamps.
2.  **Aggregation & Caching:** To prevent prohibitive token costs, raw tracks are immediately normalized and grouped by time units (day, week, month) locally on the server.
3.  **The Emotional Indexing Engine:** The backend references human-submitted text tags matching the user's tracks. These tags are calculated against a standardized reference scale to assign coordinates for:
    *   **Valence:** Positivity vs. negativity.
    *   **Energy:** Kinetic intensity vs. stillness.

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
