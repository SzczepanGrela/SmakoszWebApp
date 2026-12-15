# Smakosz

Smakosz is an engineering thesis project for discovering and reviewing restaurants and dishes in the Podkarpacie region of Poland. It combines a Blazor WebAssembly PWA with an ASP.NET Core API, PostgreSQL and a Hangfire service for background tasks. Cloudflare R2 stores photos.

## Portfolio demo

The demo includes restaurant and dish search, popularity rankings, reviews and manual moderation. Personalized recommendations and AI-assisted moderation are unavailable in this deployment.

The thesis prototype explored Neural Collaborative Filtering in PyTorch and served exported ONNX models through the API. A separate GPU worker ran training and assisted moderation, with a Raspberry Pi gateway for Wake-on-LAN. The pipeline is retained in the source. Continuous training on synthetic interactions offered too little product value to justify dedicated hardware and its operating cost, so the portfolio demo uses the simpler deployment.

## Deployment modes

The application setting `Features:MlEnabled` controls AI and recommendations. Set `Features__MlEnabled=false` on both the API and orchestrator when configuring the demo in Coolify. The browser reads the setting from the API.

Use Docker Compose 2.24.4 or newer for the demo override. It excludes the model mount and Docker socket from the application containers. Use the same setting on every API and orchestrator instance sharing a database. Stop the old orchestrator before changing modes.

```sh
docker compose -f docker-compose.yml -f docker-compose.demo.yml up -d
```

The base Compose file supports the full thesis setup. Configure the GPU worker, gateway and model storage for that mode.

See [third-party notices](NOTICE.md) for attribution.
