# 공개 소스 범위와 원본 대응

- 원본 개발 커밋: `361196643ae6002ddac47c58adc0eef05b502d0c`
- 공개용 정리일: 2026-11-17
- 기존 개발 이력을 재구성한 저장소가 아니라, 위 시점의 포트폴리오용 초기 공개 스냅샷입니다.

| 공개 경로 | 원본 경로 |
| --- | --- |
| `src/StudentRaiser/Assets/Scripts` | `StudentRaiser/Assets/Scripts` |
| `src/StudentRaiser/Assets/Editor` | `StudentRaiser/Assets/Editor` |
| `src/StudentRaiser/Assets/Plugins` | `StudentRaiser/Assets/Plugins` |
| `src/services` | `services` |
| `tests/*.cs` | `tools/tests`에서 선별 |
| `media/images` | 검토한 발표자료의 화면 자료에서 선별 |
| `docs/evidence` | 기존 검사 결과에서 선별 |

복사한 파일의 경로와 SHA256은 [source-manifest.json](evidence/source-manifest.json)에 기록합니다. `sha256`은 원본 복사 바이트, `normalized_sha256`은 Git의 LF 개행 정규화를 반영한 내용의 해시입니다. 계정 서버 설명과 Worker 설정 예시는 공개용으로 정리했습니다.

## 포함하지 않은 자료

- 전체 씬·프리팹·이미지·오디오 리소스, 외부 JMO/Cartoon FX 및 Cooked FX 원본
- Unity 캐시, 빌드 산출물, APK, WebGL 데이터 분할 파일
- 과거 백업·중복 렌더·작업 대화·개인 PC 인수인계 문서
- 실제 환경 변수·인증 키·서명 파일·계정 DB·기기 저장 기록
- 다른 게임의 스크린샷과 트레일러 파일

이 범위 때문에 공개 저장소는 완성 게임의 독립 빌드 프로젝트가 아닙니다. 코드 검토와 선별한 자동 검사는 가능하며, 완성 게임 체험은 README의 웹 링크를 사용합니다.
