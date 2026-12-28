# Listening history from ListenBrainz

Moodwave reads the listening history from [ListenBrainz](https://listenbrainz.org), an open service with a free API.

- **Sync:** `Tools/ListenBrainzClient.cs`, `ListenBrainzParser.cs` and `ListenBrainzSync.cs` fill `Output/scrobbles.db`
  (table `scrobbles`, plus `listen_mbids` with the MusicBrainz IDs ListenBrainz found). Every run reads the last 14 days
  again; `--full-sync` forces a full pass.
- **Settings:** `config.json`, section `ListenBrainz`: `User`, and optionally `Token`. Listens are public, so the token
  only gives you your own rate limit.
- **New plays** reach ListenBrainz through its own connections, for example the one to Spotify. Use only one way for the
  same plays, or ListenBrainz holds them twice.
- **Missing plays** belong on ListenBrainz, not only in `scrobbles.db`: the sync removes recent local plays that
  ListenBrainz doesn't have.
