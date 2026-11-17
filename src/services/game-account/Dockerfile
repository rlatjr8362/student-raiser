FROM node:24-bookworm-slim
WORKDIR /app
COPY --chown=node:node package.json server.mjs coupons.mjs ./
RUN mkdir -p /data && chown node:node /data
USER node
ENV HOST=0.0.0.0 PORT=8787 DATABASE_PATH=/data/accounts.sqlite
EXPOSE 8787
CMD ["node", "server.mjs"]
