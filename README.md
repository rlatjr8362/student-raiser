<div align="center">

# 수험생 키우기

**자동전투로 재화를 모으고, 강화와 직접 조작으로 더 높은 스테이지에 도전하는 2D 액션 RPG**

Unity · C# · WebGL · 김석호

[**웹에서 플레이**](https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/play/?v=6) · [게임 도감](https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/) · [제작 과정 발표자료](https://student-raiser-presentation-20261112.rlatjr8362.chatgpt.site/)

<a href="https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/play/?v=6"><img src="media/images/title-screen.png" width="250" alt="수험생 키우기 시작 화면"></a>

</div>

## 플레이 방법

1. 웹 체험판을 열고 로딩이 끝나면 **게임 시작**을 누릅니다.
2. 학교와 시험을 배경으로, 연필과 샤프 같은 학용품 무기로 싸웁니다. 기본 공격은 자동으로 진행됩니다.
3. **AUTO**로 재화를 모으거나 직접 이동해 공격을 피할 수 있습니다. 모은 재화로 강화하고 무기와 패시브를 조합해 다음 스테이지에 도전합니다.

<div align="center">
<img src="media/gameplay.gif" width="235" alt="자동전투로 적을 쓰러뜨리고 경험치를 모으는 장면">
<img src="media/sharp-piercing.gif" width="235" alt="샤프 공격이 일렬로 배치된 적을 관통하는 장면">
</div>

*왼쪽은 자동전투, 오른쪽은 샤프 관통 공격입니다. 개발 중 Unity에서 촬영한 화면입니다.*

## 구현한 기능

| 기능 | 플레이에서 확인할 수 있는 내용 |
| --- | --- |
| 전투와 성장 | 자동 공격과 수동 이동을 전환하고, 전투에서 얻은 재화로 다음 도전을 준비합니다. |
| 무기 진화 | 학용품 무기와 패시브를 조합해 공격을 바꿉니다. |
| 자동 강화 | 우선순위를 드래그해 변경하고 저장합니다. |
| 보스와 연출 | 위인 보스의 공격 예고를 보고 회피합니다. 경험치 수집음과 시작 화면 애니메이션을 구현했습니다. |

## 제작 과정

손그림 프레임에서 시작해 전투 속도와 화면 구성을 다듬었습니다. 좁은 세로 화면에서 전장이 잘 보이도록 UI를 수정하고, 그림체를 이어갈 수 있도록 캐릭터 제작 규칙을 정리했습니다. 게임 방향과 화면 설계, 결과물 선택과 수정 판단은 제가 맡았으며 코드와 이미지 제작에 AI를 활용했습니다. [제작 과정과 담당 범위](docs/development.md)

| 사례 | 살펴볼 내용 |
| --- | --- |
| [전투 UI 개선](docs/case-studies/01-ui.md) | 처음 화면과 수정 화면을 비교하고, 버튼과 정보가 전장을 덜 가리도록 바꾼 과정 |
| [자동 강화 순서 편집](docs/case-studies/02-auto-priority.md) | 드래그 미리보기와 실제 저장 결과를 일치시킨 규칙 |
| [시작 화면 연출](docs/case-studies/03-title-motion.md) | 고정 배경 위 11개 대상이 개별적으로 움직이도록 구현하고 프레임을 확인한 과정 |

## 코드와 공개 범위

Unity **6000.6.8f1**과 C#으로 제작했습니다. 저장소는 포트폴리오용 소스 발췌본이며, 씬·프리팹·전체 에셋을 포함한 완성 게임은 [웹 체험판](https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/play/?v=6)에서 확인할 수 있습니다.

- [게임·계정 서버 구조](docs/architecture.md) · [공개 코드 범위](src/README.md)
- [규칙 검사 실행](tests/README.md) · [검증 결과와 남은 작업](docs/verification.md)
- [이펙트·사운드 크레딧](CREDITS.md)

공개 웹 v6에는 시작 화면 애니메이션, 인트로, 전투가 포함됩니다. 로그인 뒤 계정 진행을 복원하는 코드는 저장소에서 확인할 수 있으며 Unity 장면 검증과 웹 배포가 남아 있습니다. Android는 개발 빌드 기록이 있습니다. [버전별 검증 범위](docs/verification.md)
