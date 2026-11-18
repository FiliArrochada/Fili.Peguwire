# syntax=docker/dockerfile:1
# Peguwire's relay as a container (docs/relay.md). Built from the repository root, with Peguwire's
# browser page (build/relay.cs leaves it in artifacts/relay/browser) as build context "site":
#   docker buildx build -f src/Fili.Peguwire.Transport.Relay.Server/Dockerfile --platform linux/amd64,linux/arm64 #     --build-context site=artifacts/relay/browser .
# An empty folder as "site" builds a relay that serves no page.
# The build stage runs on the build machine's own architecture and compiles for the target one
# (dotnet publish -a), so an arm64 image needs no emulation. The image runs as the base image's
# non-root user, listens plain on 8080, and needs Relay__Key: a reverse proxy in front gives it TLS.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
ARG VERSION=0.0.0
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Fili.Peguwire.Site/ src/Fili.Peguwire.Site/
COPY src/Fili.Peguwire.Transport.Relay.Server/ src/Fili.Peguwire.Transport.Relay.Server/
RUN dotnet publish src/Fili.Peguwire.Transport.Relay.Server/Fili.Peguwire.Transport.Relay.Server.csproj \
    -c Release -a "$TARGETARCH" --self-contained false -p:Version="$VERSION" -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
ARG VERSION=0.0.0
LABEL org.opencontainers.image.title="Peguwire relay" \
      org.opencontainers.image.description="Joins Peguwire devices to their computers; passes only ciphertext." \
      org.opencontainers.image.vendor="FiliArrochada" \
      org.opencontainers.image.version="$VERSION"
WORKDIR /app
COPY --from=build /out ./
COPY LICENSE ./LICENSE.txt
COPY --from=site . ./browser/
ENV Relay__Listen=0.0.0.0 \
    Relay__Port=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Fili.Peguwire.Transport.Relay.Server.dll"]
