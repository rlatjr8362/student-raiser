# 코드 구조

게임 규칙과 Unity 실행·화면·저장 접근을 역할별 폴더로 나눴습니다. 현재 컴포넌트와 partial 클래스를 유지한 정리이며, 독립 어셈블리나 엄격한 단방향 의존성을 완성한 상태는 아닙니다.

| 폴더 | 역할 | 먼저 볼 코드 |
| --- | --- | --- |
| `Domain` | Unity에 의존하지 않는 계산과 규칙 | [강화 순서](../src/StudentRaiser/Assets/Scripts/Domain/Combat/RunPriorityOrder.cs), [무기 타이밍](../src/StudentRaiser/Assets/Scripts/Domain/Combat/WeaponCastTiming.cs), [무기 조합](../src/StudentRaiser/Assets/Scripts/Domain/Combat/RunBuildRules.cs) |
| `Application` | 전투·성장·플레이어 진행 | [전투 코드 폴더](../src/StudentRaiser/Assets/Scripts/Application/Combat), [성장 코드 폴더](../src/StudentRaiser/Assets/Scripts/Application/Progression) |
| `Presentation` | HUD·입력·카메라·그림·효과음 | [우선순위 드래그](../src/StudentRaiser/Assets/Scripts/Presentation/UI/KnowledgePriorityDrag.cs), [시작 화면](../src/StudentRaiser/Assets/Scripts/Presentation/UI/GameTitleScreen.cs), [전투 사운드](../src/StudentRaiser/Assets/Scripts/Presentation/Effects/CombatAudio.cs) |
| `Infrastructure` | 저장·복원·계정 통신 | [저장 아카이브](../src/StudentRaiser/Assets/Scripts/Infrastructure/Persistence/SaveArchiveStore.cs), [동기화 판단](../src/StudentRaiser/Assets/Scripts/Infrastructure/Accounts/AccountSyncPolicy.cs) |
| `Bootstrap` | 초기 진입 | [초기 진입 코드](../src/StudentRaiser/Assets/Scripts/Bootstrap) |

## 전투와 성장

기본 공격은 자동으로 진행합니다. 사용자는 이동과 회피를 직접 하거나 AUTO로 전환합니다. 전투 도중에는 카드로 도구·패시브를 고르고, 게임 밖의 강화는 다음 도전에도 반영합니다. 자동 강화는 사용자가 저장한 순서를 참고합니다.

보스는 공격 전 예고와 실제 공격 시점을 나눕니다. 사운드와 이펙트는 전투 판단을 표현하며, 화면 효과 선택이 피해량과 같은 전투 규칙을 바꾸지 않도록 구성했습니다.

## 계정과 저장

Unity 클라이언트의 기록은 저장 아카이브로 묶고, 계정 서버와 revision을 대조해 저장합니다. Node.js 서버와 Cloudflare Workers·D1 구현을 함께 보관합니다. 동시 쓰기와 중복 쿠폰 요청 처리는 서버 검사에서 다룹니다.

로그인 후 자동 복원에서는 기기 기록 백업, 장면 재준비, 이전 장면의 저장 차단, 설정 재로딩을 구현했습니다. 순수 규칙·저장 검사와 컴파일은 통과했으며 실제 장면 실행과 배포는 남아 있습니다. 일반 전투 결과와 재화 계산을 서버가 모두 검증하는 구조는 아닙니다.

## 읽는 순서

1. `RunPriorityOrder.cs`로 짧은 순수 규칙을 확인합니다.
2. `KnowledgePriorityDrag.cs`와 `SurvivalPriorityOrder.cs`에서 입력·진행 연결을 확인합니다.
3. `GameTitleScreen.cs`·`TitleScreenArtwork.cs`에서 화면 연출을 확인합니다.
4. `AccountSyncPolicy.cs`·`SaveArchiveStore.cs`에서 동기화 판단과 저장 처리를 확인합니다.

[공개 범위와 원본 대응](source-map.md) · [검증 기록](verification.md)
