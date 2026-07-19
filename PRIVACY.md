# Privacy

本工具在用户本机运行，不收集、不上传、不出售任何个人数据。

Codex Pet Usage starts the locally installed `codex app-server` process and
requests account status and rate-limit metadata through its standard-input /
standard-output protocol. It does not create threads, start turns, send prompts,
or invoke model inference.

The local cache contains only the selected limit identifier, source path,
remaining percentage, reset time, window duration, and last successful refresh
time. Access tokens, refresh tokens, cookies, email addresses, prompts, chats,
and complete App Server responses are never persisted.

Local settings may contain the selected Codex executable path, startup choice,
overlay gap and opacity, and a pet-window fingerprint. These settings remain on
the user's computer and are never uploaded by the application.

No telemetry, advertising, analytics SDK, remote error reporting, database, or
cloud relay is included.
