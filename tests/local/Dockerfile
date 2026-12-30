# Builds the plugin from source, so the only thing needed on your computer is Docker.
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
RUN apk add --no-cache bash nodejs npm python3
WORKDIR /src
COPY . .
RUN ./scripts/build-plugin.sh

# docker build -f tests/local/Dockerfile --target package --output artifacts .
FROM scratch AS package
COPY --from=build /src/artifacts/ /

FROM python:3.13-alpine AS demo
RUN apk add --no-cache ffmpeg
COPY tests/integration/fixture_server.py tests/local/setup.py /

# The image Umbrel uses, with the plugin added.
FROM linuxserver/jellyfin:version-12.4ubu2604 AS jellyfin
COPY --from=build /src/artifacts/ /sports-center/
COPY tests/local/install-plugin.sh /custom-cont-init.d/
