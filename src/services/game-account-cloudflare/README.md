# 계정 서버 — Cloudflare Workers·D1

Node 서버와 별도로 Workers·D1 환경에 맞춘 계정 API 구현입니다. D1의 조건부 revision 쓰기와 쿠폰 거래, 로그인 요청·세션 저장을 다룹니다.

```sh
cd src/services/game-account-cloudflare
cp wrangler.example.jsonc wrangler.jsonc
npm ci
npm test
npm run build
```

`build`는 원본 package.json의 dry-run 명령이며 운영 배포가 아닙니다. 로컬 workerd/D1 검사는 테스트용 데이터를 사용합니다. 실제 OAuth 공급자 로그인은 별도 확인이 필요합니다.

`wrangler.example.jsonc`는 배포 구성을 설명하는 예시입니다. 로컬에서 `wrangler.jsonc`로 복사하고 자신의 DB ID와 origin을 설정합니다. Secret은 Wrangler 또는 Cloudflare의 Secret 저장 기능으로 따로 등록하며 Git에 넣지 않습니다.

- `src/worker.mjs`: 인증·세션·저장·쿠폰 API
- `migrations`: DB 테이블 초기화
- `tests`: 가상 공급자·로컬 D1 검사
