# Smakosz

Smakosz is an engineering thesis project for discovering and reviewing restaurants and dishes in the Podkarpacie region of Poland. It combines a Blazor WebAssembly PWA with an ASP.NET Core API, PostgreSQL and a Hangfire service for background tasks. Cloudflare R2 stores photos.

## Portfolio demo

[Open the Smakosz demo](https://smakosz.grela.dev/). It is a read-only catalog with sample data, restaurant and dish search, categories, menus and photos. The thesis application also supports accounts, reviews, corrections and moderation. Those workflows, personalized recommendations and AI-assisted moderation are unavailable in the public demo.

The thesis prototype explored Neural Collaborative Filtering in PyTorch and served exported ONNX models through the API. A separate GPU worker ran training and assisted moderation, with a Raspberry Pi gateway for Wake-on-LAN. The pipeline is retained in the source. Continuous training on synthetic interactions offered too little product value to justify dedicated hardware and its operating cost, so the portfolio demo uses the simpler deployment.

## Deployment modes

The application setting `Features:MlEnabled` controls AI and recommendations. Set `Features__MlEnabled=false` on both the API and orchestrator when configuring the demo in Coolify. The browser reads the setting from the API.

For the public demo, set `Features__ReadOnlyHost=smakosz.grela.dev` on the API. The browser hides account and write actions when it connects through that hostname. Keep the gateway's public write guard enabled too. The UI setting only controls the interface.

Use Docker Compose 2.24.4 or newer for the demo override. It excludes the model mount and Docker socket from the application containers. Use the same setting on every API and orchestrator instance sharing a database. Stop the old orchestrator before changing modes.

```sh
docker compose -f docker-compose.yml -f docker-compose.demo.yml up -d
```

The base Compose file supports the full thesis setup. Configure the GPU worker, gateway and model storage for that mode.

### Coolify candidate

Use `docker-compose.coolify.yml` in a separate Coolify application. The stack
uses a fresh PostgreSQL volume and disables ML. It uses a storage stub unless
an isolated R2 configuration is supplied. Assign the test hostname to `web`
on port 80. The gateway serves the frontend and `/api` on the same origin.
Keep the candidate private during acceptance.

Use the three image digests from the **Smakosz portfolio candidate images**
workflow as `SMAKOSZ_API_IMAGE`, `SMAKOSZ_CLIENT_IMAGE` and
`SMAKOSZ_ORCHESTRATOR_IMAGE`. Set `SMAKOSZ_BASE_URL` to the full test origin
and `SMAKOSZ_ALLOWED_HOSTS` to its hostname. Generate independent database,
JWT, code hashing and readiness credentials for the candidate. Keep keys
in runtime variables and set the JWT PEM values as multiline secrets.

## Transactional email

The API and orchestrator send mail through Resend over SMTP with STARTTLS on port 587.
Verify `mail.smakosz.grela.dev` in Resend and create a sending key scoped to that domain.
Set the key as a secret named `Smtp__Password` for both services in Coolify.
For Compose, set `SMAKOSZ_SMTP_PASSWORD`.
The default sender is `no-reply@mail.smakosz.grela.dev`.
Validate registration, password reset and login with two-factor authentication in a real inbox before enabling those workflows on any public deployment.

## Releases

The GitHub Actions workflows publish and deploy to the legacy hosts only when the repository variable
`SMAKOSZ_LEGACY_RELEASE_ENABLED` is set to `true`. Leave it unset when deploying the portfolio demo through Coolify.
Set the repository variable `SMAKOSZ_LEGACY_FRONTEND_HOST` to the hostname in `CF_ZONE_ID` to enable the legacy cache purge.
To enable legacy Grafana email alerts, set `GRAFANA_SMTP_ENABLED=true`, `GRAFANA_SMTP_FROM_ADDRESS` and `GRAFANA_ALERT_EMAIL` in the Compose environment alongside the SMTP credentials.

See [third-party notices](NOTICE.md) for attribution.
