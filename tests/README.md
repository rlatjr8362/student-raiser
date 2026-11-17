# 선별한 검사 실행

## 순수 C# 규칙

Python 3와 .NET SDK 8 이상이 필요합니다. Unity 라이선스나 외부 그림·이펙트 패키지는 필요하지 않습니다.

```sh
python tests/run-rules.py
```

`dotnet`이 PATH에 없으면 `DOTNET_EXE` 환경 변수에 실행 파일 경로를 지정합니다. 강화 순서 검사와 계정 동기화 정책 검사를 각각 별도 실행 파일로 컴파일합니다. 출력은 Git에서 제외한 `.test-output`에 생성됩니다.

## Node 계정 서버

Node.js 24 이상에서:

```sh
cd src/services/game-account
npm test
```

가상 공급자와 로컬 임시 DB를 사용합니다. 운영 서버나 실제 로그인 계정에 접근하지 않습니다.

## 전체 Unity 검사와의 차이

이 저장소에 선별한 검사만 독립 실행할 수 있습니다. 전체 Unity 장면·그림·외부 패키지는 포함하지 않았기 때문에 전체 게임 컴파일과 장면 실행 검사를 여기서 재현한다고 주장하지 않습니다.

[기존 결과와 남은 작업](../docs/verification.md)
