# Ratings relay

A Cloudflare Worker that lets the rating pages on GitHub Pages send answers online. GitHub Pages only serves
files, and writing to a repo needs a token that must never sit in a public page, so the worker holds the token and
does exactly one thing: it takes a rating export, checks it, and stores it as a file in the private data repo.

```
rating page (github.io)  --POST /answers + rater key-->  worker  --GitHub API-->  Moodwave-data/ratings/incoming/<rater>/<rater>-<time>.json
```

- **Who may send:** each rater's page carries a random key (`Output/rating/rater_key.txt`, `Output/users/<user>/rater_key.txt`, made when their page is built). The worker maps the key to the rater's name; the name typed into the page doesn't count. A key can do nothing but send answers for that rater.
- **What it accepts:** POST to `/answers`, at most 1 MB, JSON with `format: "moodwave-rating-v0"`, only from `ALLOWED_ORIGIN`.
- **What the token can do:** a fine-grained GitHub token for the data repo only, with *Contents: Read and write*. Nothing else.

## Setup (once)

1. **GitHub token:** github.com → Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate. Repository access: only `Moodwave-data`. Permissions: Contents → Read and write. Copy it.
2. **Worker:** Cloudflare dashboard → Workers & Pages → Create → Worker ("Hello World") → name it `moodwave-ratings` → Deploy → Edit code → replace everything with `worker.js` → Deploy. (Or from this folder: `npx wrangler deploy`.)
3. **Settings:** the worker → Settings → Variables and Secrets → Add. One variable per row: the name goes into **Key**, the content into **Value** ("+ Add" gives the next row):

   | Key | Value | Secret? |
   |---|---|---|
   | `REPO` | `ex0bit/Moodwave-data` | no |
   | `BRANCH` | `main` | no |
   | `ALLOWED_ORIGIN` | `https://ex0bit.github.io` | no |
   | `GITHUB_TOKEN` | the token from step 1 | **yes** |
   | `RATER_KEYS` | the output of `python3 scripts/rating/relay_keys.py` (after step 4) | **yes** |

4. **Point the pages at it:** in `config.json`, `"Ratings": { "RelayUrl": "https://moodwave-ratings.<your-subdomain>.workers.dev" }`. Then build the pages (builder in Moodwave-data; `--user NAME --lang de` for another rater), which creates each rater's key, run `relay_keys.py`, paste its output into `RATER_KEYS`, and publish the pages (`scripts/site/publish_site.py`, with `--user NAME` for another rater).

A new rater later: build their page, run `relay_keys.py` again, update `RATER_KEYS`, publish.

## Collecting answers

```
cd Moodwave-data && git pull
cd ../Moodwave && python3 scripts/rating/import_answers.py ../Moodwave-data/ratings/incoming/<you>/*.json
python3 scripts/rating/import_answers.py --rater NAME ../Moodwave-data/ratings/incoming/NAME/*.json
```

Every send contains all of that browser's answers so far; the import keeps the newest value per album and axis
and skips answers it already has, so sending often is fine.
