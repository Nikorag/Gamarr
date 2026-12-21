# syntax=docker/dockerfile:1.7
#
# Gamarr production image: multi-stage, multi-arch (linux/amd64, linux/arm64).
#
#   docker buildx build --platform linux/amd64,linux/arm64 -t gamarr:dev .
#
# The build stages run on the build machine's own architecture and cross-publish for the target, so no
# emulation is needed for the .NET or frontend build.

ARG DOTNET_VERSION=8.0
ARG NODE_VERSION=20.11.1

# ---- Frontend --------------------------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM node:${NODE_VERSION}-bookworm-slim AS frontend

WORKDIR /build

COPY package.json yarn.lock .yarnrc tsconfig.json ./
RUN yarn install --frozen-lockfile --network-timeout 600000 --ignore-scripts

COPY frontend ./frontend
RUN yarn build --env production

# ---- Backend ---------------------------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}-bookworm-slim AS backend

ARG TARGETARCH
ARG VERSION=""
ARG BRANCH="docker"

WORKDIR /build

# .editorconfig holds the analyzer settings the build is checked against (warnings are errors); SolutionDir
# (set below) points the analyzers at src/stylecop.json, as building the solution does; Core embeds Logo/64.png.
COPY global.json .editorconfig ./
COPY Logo ./Logo
COPY src ./src

# Gamarr.Console is the application; Sonarr.Mono is loaded at runtime on Linux for file system and
# permission handling, so both are published into the same folder.
RUN set -eu; \
    case "$TARGETARCH" in \
      amd64) rid=linux-x64 ;; \
      arm64) rid=linux-arm64 ;; \
      *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    if [ -n "$VERSION" ]; then \
      sed -i -e "s#<AssemblyVersion>[0-9.*]*</AssemblyVersion>#<AssemblyVersion>$VERSION</AssemblyVersion>#" \
             -e "s#<AssemblyConfiguration>[\$()A-Za-z-]*</AssemblyConfiguration>#<AssemblyConfiguration>$BRANCH</AssemblyConfiguration>#" \
             src/Directory.Build.props; \
    fi; \
    for project in src/NzbDrone.Console/Sonarr.Console.csproj src/NzbDrone.Mono/Sonarr.Mono.csproj; do \
      dotnet msbuild -restore "$project" -nologo -v:minimal \
        -p:Configuration=Release -p:Platform=Posix -p:SelfContained=true \
        -p:RuntimeIdentifiers=$rid -p:SolutionDir=/build/src/ -t:PublishAllRids; \
    done; \
    mkdir -p /app; \
    cp -r "_output/net8.0/$rid/publish" /app/bin; \
    rm -f /app/bin/*.pdb /app/bin/ServiceInstall.* /app/bin/ServiceUninstall.* /app/bin/Sonarr.Windows.*

COPY --from=frontend /build/_output/UI /app/bin/UI
COPY LICENSE.md COPYRIGHT.md /app/

# ---- Runtime ---------------------------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/runtime-deps:${DOTNET_VERSION}-bookworm-slim

ARG VERSION=""

LABEL org.opencontainers.image.title="Gamarr" \
      org.opencontainers.image.description="Automated game library manager for ROM collections, based on Sonarr" \
      org.opencontainers.image.licenses="GPL-3.0-only" \
      org.opencontainers.image.version="${VERSION}"

# libsqlite3 is loaded by the database layer; curl serves the health check.
RUN apt-get update \
 && apt-get install -y --no-install-recommends libsqlite3-0 curl \
 && rm -rf /var/lib/apt/lists/* \
 && groupadd --gid 1000 gamarr \
 && useradd --uid 1000 --gid gamarr --home-dir /config --no-create-home --shell /usr/sbin/nologin gamarr \
 && mkdir -p /config /roms /downloads \
 && chown gamarr:gamarr /config /roms /downloads

COPY --from=backend /app /app

# Every setting in config.xml can also be given as Gamarr__<Section>__<Name>, e.g. Gamarr__Server__Port.
ENV Gamarr__Server__Port=6464 \
    Gamarr__Server__BindAddress=* \
    Gamarr__Update__Mechanism=Docker \
    Gamarr__App__LaunchBrowser=false \
    DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false \
    TZ=Etc/UTC

USER gamarr
WORKDIR /config
VOLUME ["/config"]
EXPOSE 6464

HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --retries=3 \
  CMD curl -fsS "http://127.0.0.1:${Gamarr__Server__Port}${Gamarr__Server__UrlBase}/ping" > /dev/null || exit 1

# exec form: SIGTERM from `docker stop` or Kubernetes reaches Gamarr, which shuts down cleanly.
ENTRYPOINT ["/app/bin/Gamarr", "-nobrowser", "-data=/config"]
