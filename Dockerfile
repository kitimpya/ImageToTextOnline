# The website that sells ImageToText Panda. The Windows app itself is built by GitHub Actions.
FROM node:22-alpine
WORKDIR /app
COPY package.json ./
COPY web ./web
ENV NODE_ENV=production PORT=80
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=4s CMD wget -qO- http://127.0.0.1:${PORT}/health || exit 1
CMD ["node", "web/server.mjs"]
