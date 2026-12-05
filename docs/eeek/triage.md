# Stress-test triage (29 Nov 2026)

Triage of `gemini_stress-test.md` and `lovable_stress-test.md`. Both audited **draft 3** of the middle layer, before the draft 3.1 rewrite. Decisions marked *(Jens)* were made explicitly.

| Finding | Source | Verdict | Where |
|---|---|---|---|
| Delta lookup leaks misses | Gemini 1.2 | Fixed in 3.1 (static delta file) | middle layer §6.4 |
| Snapshot diffs | Lovable 2.2 | Fixed in 3.1. Correction: a lexicon change rewrites every row, so its diff is ~full size → freeze lexicon per major version | parametrics §9.1, middle layer §6.4 |
| Sybil poisoning of contributions | Gemini 1.1 | Adopted: raw `top_tags` + server recompute; popular tracks only via builder fetch; quarantine size cap | middle layer §7.3, §8.1 |
| Forged device-built payloads | Gemini 1.3 | Adopted: MusicBrainz masking protects honest users only; real boundary is model-side + output scan | middle layer §11 |
| `SEV-math` vs. parametrics fork | Gemini 2.1, Lovable 5 | Adopted: legacy docs archived; archetypes + visuals moved to `rendering-spec.md`, seed words to parametrics §1.4 | `archive/legacy-3bit/` |
| 12-byte row can't express per-axis source | Gemini 2.2 | Adopted: `flags` repacked (3-bit angle mask, tier, q_meta, verified) | middle layer §6.1 |
| Quantization near thresholds | Gemini 2.3 | Adopted: dequantize first, thresholds after | parametrics §1.5 |
| Niche hit rates, artist table | Gemini 3.1 | Adopted: ~250k-artist table in the snapshot | middle layer §6.2, §7.3 |
| Normalization of live/acoustic/remix | Gemini 3.2, Lovable 2.1 | Adopted (structural variants stay in the key). Rejected: NFKD (NFKC stays) | middle layer §5.5 |
| 2¢ ledger vs. payment fees | Gemini 4.1 | Adopted: $5 minimum, starter credits, price after model benchmark | product-spec §4 |
| Shared key spikes | Gemini 4.2 | Adopted: BYO key permanent; artist table cuts calls | middle layer §4 |
| Spotify/Apple OAuth | Gemini 4.3 | Adopted: deferred to v2, on-device export in v1 | product-spec §3 |
| Contribution consent (TDDDG §25) | Gemini 4.4 | Adopted *(Jens)*: explicit opt-in at onboarding | middle layer §9.2 |
| Artist fallback "flatlines" SEV | Lovable 1.1 | Partly: 60–85% figure unmeasured; family-diff remedy doesn't work for artist-only tracks. Insufficient Evidence is honest. Added optional cross-artist half-weight variant to test | parametrics §4 |
| Post-gap priming | Lovable 1.2 | Adopted: "Recalibrating" state | parametrics §4, rendering §2 |
| 2D vs. 3D angles | Lovable 1.3 | Already a test question; expected RMS ≈ 1.81 vs. 1.71 rad, small | parametrics §9.2 |
| Proactive crawl before agreement | Lovable 2.3 | Adopted *(Jens)*: demand-driven until Last.fm agrees | middle layer §7.2, §13.1 |
| "Escape hatch" / therapy claims | Lovable 3.1 | Adopted: de-medicalized, "Eras in Reverse" | product-spec, moodwave.MD |
| Splash readability | Lovable 3.2 | Adopted: Splash = art, River = analysis | rendering-spec |
| Sleep-shift inference | Lovable 3.3 | Partly *(Jens)*: manual first, hints only at ≥ 300 plays/month, ≥ 3 h shift, ≥ 3 months | TODO §1 |
| Force kind mode on hard times | Lovable 4.1 | Rejected *(Jens)*: user decides; roast mode already softens (Shared Rule 7) | personas |
| Unit economics table | Lovable 4.2 | Prices in the table aren't from any Moodwave doc; conclusion (prompt caching is essential) holds | product-spec §4 |
| product-spec vs. architecture | Lovable 5 | Adopted: product-spec points to the device-first architecture | product-spec |
