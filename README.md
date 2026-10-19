# Priority Volumes Coop

Unity 6000.3.10f1 기반 2인 협동 prototype입니다. Host는 블럭 배치와 우선순위를 조정하고, Join은 내부를 탐색합니다.

## 프로젝트 실행

1. 저장소를 clone하고 Unity Hub에서 프로젝트 폴더를 추가합니다.
2. Unity 6000.3.10f1로 열고 Package import가 끝날 때까지 기다립니다. Unity MCP의 Git dependency를 받으려면 Git과 인터넷 연결이 필요합니다.
3. `Assets/Coop.unity`를 열어 Play합니다.
4. 두 실행 instance에서 각각 Host와 Join을 선택합니다. 같은 PC에서는 `127.0.0.1`, 기본 TCP 포트는 `27841`입니다.

## Editor에서 맵 제작

- `Coop Map > Authoring - Original Blocks`의 Prefab instance를 편집합니다.
- `Assets/Prefabs/Blocks`에 BlockA, BlockB, BlockC 원본 Prefab이 있습니다. 자식 Shell, Interior, Gimmicks에서 벽·바닥·내부 구조·기믹을 수정합니다.
- Transform의 Position과 양수 Scale로 위치와 크기를 조절합니다. 현재 clipping은 axis-aligned box만 지원하므로 Rotation은 0으로 유지합니다.
- `BlockAuthoring.Priority`는 큰 값이 우선하며, 동률이면 Hierarchy 순서로 결정합니다.
- `BlockSolid`의 BoxCollider가 실제 clipping과 충돌 geometry의 원본입니다. 임의 Mesh Boolean은 지원하지 않습니다.
- `BlockGimmick`에서 Signal/Exit와 상호작용 거리를 설정합니다.
- `Player Start (feet)`의 Transform으로 시작 위치와 시점 방향을 설정합니다.
- Scene을 저장하면 다음 Play에 반영됩니다. Play 중 생성되는 `Coop Runtime (generated)`와 clipping 결과는 원본과 분리되며 Reset은 Play 시작 당시 Scene snapshot을 복원합니다.
- Host가 제작 geometry와 기믹 데이터를 Join에 전달합니다. 양쪽 실행 파일은 같은 코드 버전을 사용해야 합니다.

## Build와 검증

- `BuildCoop.Build`는 제작된 Scene을 보존하며 Windows x64 player를 상위 폴더의 `Deliverables/Windows-Coop-MouseXZ`에 만듭니다.
- `Coop > Validate Authored Map`: 제작 데이터 검사.
- `Coop > Tests > Verify Authoring and Play Roundtrip`: 제작 데이터, TCP 전달, 실제 Play/Stop 원본 보존 검사.
- `Coop > Tests > Build Verification Player`: `work/AuthoringVerificationPlayer`에 검증용 Windows player 생성.
- 검증용 player를 `--host --verify-coop`와 `--join 127.0.0.1 --verify-coop`로 실행하면 기존 협동 회귀 검사를 수행합니다. 이 검사는 기본 3블럭 데모 배치를 전제로 합니다.
- Editor 제작 검증 24개와 두 프로세스 협동 검증 51개가 2026-10-18에 통과했습니다. 다른 두 PC 사이의 LAN 접속은 별도 검증이 필요합니다.

`Assets`와 `.meta`, `Packages`, `ProjectSettings`를 version control에 포함합니다. Unity cache, build, 개인 설정과 검증 결과는 제외합니다.

기존 게임 조작과 prototype 규칙은 [README-KO.md](README-KO.md)를 참고하세요. 해당 문서의 배포 경로와 과거 검증 기록은 이전 작업 기준이며, 현재 제작 구조는 이 문서를 기준으로 합니다.
