# Gamarr's FlareSolverr: the official image plus phone emulation for requests that ask for it ("emulateMobile": true).
# See gamarr_mobile.py. Bump FLARESOLVERR_VERSION deliberately: the launcher wraps one FlareSolverr function and
# refuses to start if a new version has changed it.
ARG FLARESOLVERR_VERSION=v3.5.2
FROM ghcr.io/flaresolverr/flaresolverr:${FLARESOLVERR_VERSION}

LABEL org.opencontainers.image.title="gamarr-flaresolverr" \
      org.opencontainers.image.description="FlareSolverr with phone emulation for Gamarr's Direct download client" \
      org.opencontainers.image.source="https://github.com/Nikorag/gamarr"

COPY --chmod=644 gamarr_mobile.py /app/gamarr_mobile.py

CMD ["/usr/local/bin/python", "-u", "/app/gamarr_mobile.py"]
