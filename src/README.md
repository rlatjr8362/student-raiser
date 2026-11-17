# 공개 소스 안내

`StudentRaiser`에는 Unity 게임의 C# 코드, Editor 도구와 Android/WebGL 플랫폼 플러그인을 보관합니다. Unity 버전과 패키지 파일은 원본 환경을 설명하기 위해 함께 기록했습니다.

**이 폴더는 완성된 Unity 프로젝트가 아닙니다.** 씬·프리팹·Resources와 외부 이펙트 패키지가 빠져 있어 Unity Hub로 바로 열어 완성 게임을 실행하거나 빌드할 수 없습니다. 코드에 나타나는 CartoonFX 타입과 Resources 경로는 원본 프로젝트의 의존성입니다.

- 게임 규칙: [Domain](StudentRaiser/Assets/Scripts/Domain)
- 전투·성장: [Application](StudentRaiser/Assets/Scripts/Application)
- 화면·입력·연출: [Presentation](StudentRaiser/Assets/Scripts/Presentation)
- 저장·계정: [Infrastructure](StudentRaiser/Assets/Scripts/Infrastructure)
- 계정 서버: [Node.js 구현](services/game-account/README.md), [Cloudflare 구현](services/game-account-cloudflare/README.md)

[설치 없이 웹게임 플레이](https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/play/?v=6) · [검사 실행](../tests/README.md)
