# 한 장의 시작 화면에 개별 움직임 넣기

## 문제

대표 이미지를 시작 화면으로 사용하면서, 그림의 구도와 읽기 쉬운 제목은 유지하고 캐릭터의 움직임을 추가하고 싶었습니다. 첫 조정은 부드럽지만 움직임이 잘 보이지 않아 이동 폭을 다시 조정했습니다.

## 선택한 방법

- 방·주인공·로고는 고정했습니다.
- 보스 4명, 미니보스 6개, 마법책 1개를 분리해 11개 대상에 각기 다른 주기와 위상을 적용했습니다.
- 정현파와 소수점 위치를 사용하고, 첫 1.2초 동안 서서히 움직이게 했습니다.
- 전투 시간과 별개로 갱신해 시작 화면이 전투 진행을 앞당기지 않게 했습니다.
- 시작 버튼을 누르면 타이틀 레이어를 정리하고 인트로를 한 번 엽니다.

<img src="../../media/images/title-screen.png" width="300" alt="레이어를 분리해 움직임을 적용한 시작 화면의 원화">

실제 움직임과 인트로 전환은 [공개 웹게임](https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site/play/?v=6)에서 확인할 수 있습니다.

## 확인

기존 Windows 실행 검사에서 457개 프레임 표본의 고정 대상 변환이 유지됐습니다. 프레임 시간 중앙값 16.67ms, 95백분위 16.81ms였고, 버튼의 프레임당 최대 이동은 0.1167px였습니다. 두 시점의 화면을 비교해 고정 영역의 픽셀은 같고 움직이는 영역은 변하는지도 확인했습니다.

이 수치는 당시 Windows 검사 환경의 결과이며, 모든 기기나 WebGL의 성능을 보장하는 수치는 아닙니다.

## 관련 코드와 근거

- [GameTitleScreen.cs](../../src/StudentRaiser/Assets/Scripts/Presentation/UI/GameTitleScreen.cs)
- [TitleScreenArtwork.cs](../../src/StudentRaiser/Assets/Scripts/Presentation/UI/TitleScreenArtwork.cs)
- [실행 검사 코드](../../src/StudentRaiser/Assets/Scripts/Application/Combat/RunTitleMotionQa.cs)
- [실행 결과](../evidence/title-motion.txt) · [픽셀 대조](../evidence/title-pixels.json)
