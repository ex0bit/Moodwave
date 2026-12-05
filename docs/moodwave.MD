# Project: Moodwave

### What It Is
**Moodwave** is an open-source, interactive web applet that maps a user's multi-decade life story through the emotional architecture of their listening history, transforming passive music data into a dynamic "emotional weather map."

---

### The Core Problem It Solves
Mainstream streaming algorithms suffer from **"algorithmic fatigue."** If a user goes through a heavy, melancholic phase and starts listening to moody tracks, mainstream platforms lock them into a feedback loop, amplifying that tone. Moodwave uses a user's *entire historical data footprint* to understand their true sonic DNA and offer an intentional way out.

---

### How It Works

* **The Extraction:** The applet pulls a user's lifetime listening history and timestamps from **ListenBrainz** or from the user's own data exports (Spotify, Last.fm). It started out on the Last.fm API; since Last.fm made its API a Pro feature (Dec 2026), Moodwave runs on open sources.
* **The Emotional Index:** Instead of relying on corporate, closed audio APIs, Moodwave looks at open **Discogs** genres and styles and, from v1, **crowd ratings** (people placing albums on the mood axes by comparison); community tags (e.g., *"melancholic," "energetic," "dark alternative"*) were used to develop the engine, not in the product to calculate an autonomous rating system for Valence (emotional positivity) and Energy (kinetic intensity).
* **The Landscape:** It plots a fluid, year-by-year rolling average wave diagram across the decades. Users can visually track their life's major milestones, intense party eras, quiet drop-offs, and emotional recoveries.

---

### Key Features & Monetization

* **The Free Tier (Virality Hook):** Full access to the interactive timeline, the macro mood diagram, and historical data scrolling. Perfectly optimized for sharing on Discord and Reddit.
* **The "Sonic Breakdown" (Premium Unlock):** Witty, candid, slightly roasting AI reviews of the user's past eras by a cast of reviewer personas (`moodwave-ai-personas.md`).
* **"Eras in Reverse":** A user-triggered mix built from any era of the user's *own* history (or from their historical high-energy peaks, if they ask for it), exported on the device as a playlist file or tracklist. Offered, never pushed; no mood-fixing claims (see `product-spec.md`).
* **Physical Manifestation:** A print-on-demand integration allowing users to order minimalist, high-quality vector poster prints of their custom lifetime "Sonic Architecture."