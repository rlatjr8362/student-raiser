# AUTO 강화 순서를 드래그로 바꾸기

## 문제

자동전투에서도 원하는 도구와 강화를 먼저 선택할 수 있어야 했습니다. ▲/▼로 한 칸씩 바꾸는 방식에 더해, 목록에서 원하는 위치로 직접 옮기는 입력을 추가했습니다.

## 선택한 방법

- 카드 본문이나 손잡이를 잡아 위아래로 옮기면, 들어갈 자리와 변경될 순서를 미리 표시합니다.
- 가장자리로 끌면 전투 일시정지 중에도 목록이 스크롤됩니다.
- 목록 안에 놓는 순간만 순서를 확정하고 한 번 저장합니다.
- 단순 클릭은 순서를 바꾸지 않습니다. 목록 밖에 놓기·Esc·포커스 이탈·화면 종료는 미확정 변경을 취소합니다.
- 기존 ▲/▼ 버튼은 유지했습니다.

| 변경 전 | 변경 후 |
| --- | --- |
| <img src="../../media/images/priority-before.jpg" width="270" alt="강화 순서 변경 전"> | <img src="../../media/images/priority-after.jpg" width="270" alt="강화 순서 변경 후"> |

## 코드에서 나눈 역할

| 역할 | 코드 |
| --- | --- |
| 순서 이동과 미리보기 계산 | [RunPriorityOrder.cs](../../src/StudentRaiser/Assets/Scripts/Domain/Combat/RunPriorityOrder.cs) |
| 최종 위치 반영과 저장 연결 | [SurvivalPriorityOrder.cs](../../src/StudentRaiser/Assets/Scripts/Application/Progression/SurvivalPriorityOrder.cs) |
| 드래그 입력·미리보기·스크롤 | [KnowledgePriorityDrag.cs](../../src/StudentRaiser/Assets/Scripts/Presentation/UI/KnowledgePriorityDrag.cs) |

## 확인

가능한 목록 길이와 출발·도착 순위 조합에 대해 카드 누락·중복, 미리보기와 확정 순서 일치, 역이동, 잘못된 인덱스의 무변경을 검사했습니다. 기존 기록은 **2,924,170개 검사 통과**입니다. 이 숫자는 규칙 검사의 assertion 수이며, 독립적인 이용자 테스트 수를 뜻하지 않습니다.

[검사 코드](../../tests/PriorityOrderTests.cs) · [결과 원문](../evidence/priority-rules.txt) · [실행 안내](../../tests/README.md)
