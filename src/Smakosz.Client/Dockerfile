FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Smakosz.slnx ./
COPY src/Smakosz.Domain/Smakosz.Domain.csproj src/Smakosz.Domain/
COPY src/Smakosz.Application/Smakosz.Application.csproj src/Smakosz.Application/
COPY src/Smakosz.Client.Shared/Smakosz.Client.Shared.csproj src/Smakosz.Client.Shared/
COPY src/Smakosz.Client.Ops/Smakosz.Client.Ops.csproj src/Smakosz.Client.Ops/
COPY src/Smakosz.Client/Smakosz.Client.csproj src/Smakosz.Client/
RUN dotnet restore src/Smakosz.Client/Smakosz.Client.csproj

COPY src/Smakosz.Domain/ src/Smakosz.Domain/
COPY src/Smakosz.Application/ src/Smakosz.Application/
COPY src/Smakosz.Client.Shared/ src/Smakosz.Client.Shared/
COPY src/Smakosz.Client.Ops/ src/Smakosz.Client.Ops/
COPY src/Smakosz.Client/ src/Smakosz.Client/
RUN test -f src/Smakosz.Client/wwwroot/appsettings.json \
    || echo '{}' > src/Smakosz.Client/wwwroot/appsettings.json
WORKDIR /src/src/Smakosz.Client
# Version the link before publish so the offline manifest includes the same CSS.
RUN dotnet msbuild -target:ConcatCss \
    && fingerprint=$(sha256sum wwwroot/css/app.css | cut -c1-16) \
    && test "${#fingerprint}" -eq 16 \
    && cp wwwroot/css/app.css "wwwroot/css/app.${fingerprint}.css" \
    && sed -i "s|href=\"css/app\.css\"|href=\"css/app.${fingerprint}.css\"|" wwwroot/index.html \
    && grep -Fq "href=\"css/app.${fingerprint}.css\"" wwwroot/index.html
WORKDIR /src
RUN dotnet publish src/Smakosz.Client/Smakosz.Client.csproj -c Release -o /app/publish --no-restore
RUN sh src/Smakosz.Client/prepare-nginx-config.sh /app/publish/wwwroot/index.html \
      src/Smakosz.Client/nginx.conf /app/publish/nginx.conf

FROM nginx:alpine AS runtime
RUN apk add --no-cache curl
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
COPY --from=build /app/publish/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
