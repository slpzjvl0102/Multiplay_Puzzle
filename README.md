# Multiplay Puzzle — 2인 비대칭 협동 블록 퍼즐

> 이전 저장소 이름은 PriorityVolumesCoop입니다. Unity 프로젝트와 빌드 파일 이름(`PriorityVolumesCoop.exe`, `Coop.exe`)은 아직 예전 이름을 씁니다.

한 명은 블록 **안**을 걸어 다니며 탐험하고, 다른 한 명은 블록 **밖**에서 블록을 옮겨 길을 만들어 주는 2인 협동 퍼즐 게임 prototype입니다.
블록이 서로 겹치면 우선순위가 높은 블록이 겹친 공간을 차지하고, 두 방의 내부 맵이 하나로 이어집니다.

- 엔진: Unity 6000.6.0f1 + URP 17.6.0, Windows x64
- 네트워크: 직접 구현한 TCP Host/Join (같은 PC 또는 LAN, 기본 포트 27841)
- 상태: 2차 prototype. 블록 배치·겹침·우선순위, Control Mode, Inventory, Key/Exit, Stage 전환까지 플레이할 수 있습니다. 퍼즐 Stage는 제작 중입니다.

<!-- 스크린샷 자리: 탐색자 시점(블록 내부), 배치자 시점(블록 외부와 Inventory), 블록이 겹쳐 방이 이어지는 장면 -->

## 게임 소개

### 두 역할

| | 탐색자 (Join) | 배치자 (Host) |
|---|---|---|
| 시점 | 1인칭, 블록 내부를 봄 | 외부 시점, 블록 외벽만 봄 |
| 하는 일 | 걷고 점프하며 Key를 찾고 Exit에 도착 | Inventory에서 블록을 꺼내 배치하고, 위치와 우선순위를 바꿔 길을 만듦 |
| 소통 | Ping으로 위치 표시, Screenshot으로 지금 보이는 장면을 공유 | 탐색자가 보낸 Screenshot과 몸 위치 표시로 내부 상황을 짐작 |

배치자는 내부 구조와 단서를 볼 수 없고, 탐색자는 블록 배치 화면을 볼 수 없습니다. 그래서 두 사람이 서로 본 것을 전달해야만 풀리는 구조입니다. 비대칭 협동 구조는 We Were Here에서 영감을 받았습니다.

### 핵심 규칙

- **블록 겹침과 우선순위:** 블록이 겹치면 우선순위가 높은 블록이 겹친 공간을 차지하고, 낮은 블록의 벽은 그만큼 잘려 두 방이 이어집니다. 배치자는 블록의 위치뿐 아니라 우선순위 순서도 바꿀 수 있습니다.
- **Control Mode:** 배치자가 블록을 옮기는 동안 탐색자의 몸은 제자리에 고정되고, 탐색자는 관찰 카메라로만 날아다니며 내부를 확인합니다. 탐색자가 들어 있는 블록은 잠겨 빨간 모서리로 표시되고 움직일 수 없습니다.
- **안전 규칙:** 배치 결과 몸이 벽에 끼면(빨간 표시) Control Mode를 끌 수 없습니다. 배치를 고치거나 Undo해야 합니다.
- **Stage 기믹:** 가시 바닥(닿으면 Reset), 얼음 바닥(미끄러짐), Key와 Exit.

### 설계하면서 바꾼 점

과제 피드백에서 두 플레이어의 공동 플레이가 부족하다는 지적을 받아, 블록을 아무 데나 옮길 수 있던 구조에서 퍼즐에 필요한 조작만 남기는 방향으로 바꾸고 있습니다.
기본 맵의 블록은 고정하고 Inventory 블록만 옮기게 하며, 퍼즐을 풀기 전까지 잠겨 있는 Puzzle Anchor 블록을 넣는 설계를 정했습니다. 이 두 가지는 아직 구현 전입니다.

### Stage 구성 (2차 prototype)

1. **Stage 1 — 배치자 학습:** 시작 지점과 도착 지점 사이에 가시가 있고, Inventory의 Floor와 Bridge로 길을 놓습니다.
2. **Stage 2 — 탐색자 학습:** Screenshot과 Ping 쓰는 법을 익힙니다.
3. **Stage 3 — Sliding Puzzle:** 제작 중입니다.

지금 저장소의 Bootstrap에는 Stage01, Stage02가 연결되어 있습니다.

## 조작 요약

- **배치자:** 우클릭 회전, 가운데 버튼·WASD 카메라 이동(Q/E 상하, Shift 빠르게), 블록 표면 좌드래그로 XZ 이동, 선택 중 휠로 Y 높이, Alt 정밀 이동, Ctrl+Z/Ctrl+Y Undo/Redo. 우측 목록에서 우선순위 변경.
- **탐색자:** WASD 이동, Shift 달리기, Space 점프, E 상호작용, G Ping, F Screenshot. Control Mode 중에는 WASD 관찰 비행, E 상승/Q 하강.

## 기술적으로 신경 쓴 부분

- 겹친 블록의 벽·바닥을 우선순위에 따라 직육면체 단위로 잘라 렌더링과 Collider를 함께 다시 만듭니다(임의 Mesh Boolean 없이 axis-aligned box만 사용).
- Host가 world를 소유하고 Join은 이동만 보내는 구조로, 재접속 때 world와 최신 Screenshot을 복원합니다.
- Bootstrap Scene이 TCP 세션을 유지한 채 Stage Scene만 Additive로 교체합니다.
- 제작·렌더 우선순위·경계·Inventory·두 프로세스 TCP 동기화를 Editor 메뉴와 검증용 Player로 자동 검사합니다(아래 개발 문서의 검증 기록 참고).

---

# 개발 문서

아래는 개발하면서 쌓은 제작 방법과 변경·검증 기록입니다. 예전 조작·규칙 설명은 [README-KO.md](README-KO.md)에 있습니다.


## 프로젝트 실행

1. `git clone https://github.com/slpzjvl0102/Multiplay_Puzzle.git`으로 저장소를 받고 Unity Hub에서 프로젝트 폴더를 추가합니다.
2. Unity 6000.6.0f1로 열고 Package import가 끝날 때까지 기다립니다. Unity MCP의 Git dependency를 받으려면 Git과 인터넷 연결이 필요합니다.
3. `Assets/Bootstrap.unity`를 열어 Play합니다. 맵 편집은 `Assets/Stage01.unity`에서 진행합니다.
4. 두 실행 instance에서 각각 Host와 Join을 선택합니다. 같은 PC에서는 `127.0.0.1`, 기본 TCP 포트는 `27841`입니다.

## Editor에서 맵 제작

- `Coop Map > Authoring - Original Blocks`의 Prefab instance를 편집합니다.
- `Assets/Prefabs`에 BasicRoom, DoorRoom, BridgeFloor 등 block 원본 Prefab이 있습니다(목록은 아래 '새 Prefab과 config' 표). 자식 Shell, Interior, Gimmicks에서 벽·바닥·내부 구조·기믹을 수정합니다. 예전 BlockA, BlockB, BlockC는 `Assets/Tests/LegacyScale`의 검증 fixture로만 남아 있습니다.
- Transform의 Position과 양수 Scale로 위치와 크기를 조절합니다. Rotation은 X/Y/Z 각 축의 90° 단위로 설정할 수 있습니다. 부모와 BlockSolid의 Rotation도 90° 단위를 사용하고 Scale은 양수로 유지합니다.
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

## Host Inventory와 Toolbar

- `CoopMapAuthoring.Catalog`에 `CoopBlockCatalog` Asset을 연결합니다. 미지정 시 `Resources/DefaultBlockCatalog`를 사용합니다. 기본 A/B/C 수량은 각각 3이며 Scene의 기존 배치는 차감하지 않습니다.
- Project의 `Create > Coop > Block Catalog`로 Catalog를 만들고 Entries에 Display Name, Color, BlockAuthoring Prefab, Initial Count를 지정합니다. 등록만으로 새 종류를 사용할 수 있습니다. Prefab root가 비활성이어도 캡처하며, 의도적으로 비활성화한 자식은 제외합니다.
- `CoopMapAuthoring.Ui Layout`에서 Inventory Size, Inventory Offset, Padding, Background Alpha를 조정합니다. 수치는 1920×1080 기준이며 화면에 맞게 제한됩니다. 기본 배경 alpha는 0.4이고 텍스트·색상에는 적용되지 않습니다.
- Host Inventory는 Control OFF와 연결 해제 중에도 조회·스크롤할 수 있습니다. 배치는 연결된 Host의 Control ON에서만 가능합니다. 항목 선택 → 외곽선 Preview → World 좌클릭으로 확정하며, 마우스 XZ/휠 Y는 Stage Grid를 사용합니다(기본 20 units, Enabled로 해제 가능). Preview는 충돌·기믹·네트워크·Undo에 참여하지 않습니다.
- Esc는 Preview 취소 → Popover 닫기 → 선택 해제 순서입니다. Control OFF, 연결 해제, Reset도 Preview를 취소합니다. 취소는 재고를 차감하지 않습니다.
- 상단 Toolbar의 배치 목록/XYZ/Priority에서 기존 선택·Shift 다중 선택·좌표 편집·우선순위 기능을 사용합니다. 신규 ID는 배열 끝에 append하며 Priority 목록의 끝은 **최저 우선순위**입니다.
- 확정 한 번은 Undo 한 번으로 제거되고 재고가 복구됩니다. Redo는 같은 ID와 재고를 복원합니다. 몸 위치·현재 Control·잠금은 history로 되돌리지 않습니다. Reset은 Play 시작 Scene과 초기 재고를 복구합니다.
- 최대 128개와 TCP 4 MiB 한도를 검사하며 Snapshot에는 향후 상태 변화용 64 KiB 여유를 둡니다. 실패한 배치는 부분 적용하거나 재고를 차감하지 않습니다. Host/Join 모두 이 버전의 Player를 사용하세요.

## 격리된 Inventory 검증

Runtime 렌더링도 `state.order`를 따릅니다. 하위 블럭의 외곽선은 상위 블럭의 닫힌 영역에서 잘라 동일 경계에 중복 표시하지 않습니다. Solid Material은 opaque Render Queue 안에서 상위 Priority를 나중에 그리며, 기존 Depth Test/Write는 유지합니다. 동일 위치·크기의 블럭에서는 상위 블럭만 표시됩니다. 원본 Prefab을 편집하는 Scene view는 이 Runtime 결과와 별개입니다. `Coop > Tests > Render Priority (isolated)`와 격리 Play/Stop 검사에서 검증할 수 있습니다.

벽 연결면은 겹치는 면의 footprint를 해당 BlockSolid 두께 전체에 투영해 제거합니다. 따라서 벽 두께보다 얕게 겹치거나 정확히 맞닿아도 얇은 벽 조각이 남지 않습니다. 떨어진 방과 같은 평면의 외벽은 유지하며, Floor/Interior의 Priority clipping 기준은 그대로입니다. `Coop > Tests > Boundary Thickness (isolated)`에서 방향·두께·겹침 깊이·Priority·부분 개구부 회귀 검사를 실행할 수 있습니다.

- `Coop > Tests > Inventory State and Layout (isolated)`: 별도 Fixture에서 상태·직렬화·한도·입력 영역 검사. 사용자 Scene을 생성기로 덮어쓰지 않습니다.
- `Coop > Tests > Inventory Play Stop (isolated)`: `playModeStartScene`으로 Fixture만 Play하고 원래 Scene으로 복귀합니다. Preview·fragment 정리와 Scene/Prefab 보존을 검사합니다.
- `Coop > Tests > Build Isolated Inventory Player`: Fixture만 `work/InventoryVerificationPlayer/Coop.exe`로 Build합니다. 기존 배포 파일을 교체하지 않습니다. Unity가 미저장 Scene 저장 여부를 물으면 제작 상태를 먼저 확인하세요.
- 해당 테스트 Player 두 개를 `--host --verify-inventory --port 27965`와 `--join 127.0.0.1 --verify-inventory --port 27965`로 실행합니다. 결과는 테스트 Player 폴더의 `Verification`에 생성됩니다. 기존 `--verify-coop` 좌표 기반 검사는 이 Fixture에서만 실행하세요.
- 2026-10-19: 상태/Layout 57개, 실제 두 Player Inventory/TCP 54개, 기존 협동 규칙 51개, 격리 Play/Stop 12개 통과. 실제 UI 입력에서 빠른 UI→World 드래그 누수를 수정하고 재검증했습니다. 다른 PC의 LAN, 장시간/대규모 성능은 미검증입니다.


## 현재 제작 크기 — 2026-10-22 변경

Snap 기본값과 Stage1~3 config, 현재 Coop Scene의 Grid Step을 **1 unit**로 변경했습니다. `Assets/Prefabs`의 block 5개 및 `Assets/Prefabs/Blocks`의 block 4개는 **2×2×2 units**입니다. 플레이어 height=1.7/radius=0.27은 유지합니다. 새 기본 Floor/Wall 두께는 0.1이며 DoorRoom은 바닥 위 유효 높이 1.85, 폭 0.9입니다. Key/Exit와 StageRoot는 block이 아니므로 정육면체 변환에서 제외합니다. Scene instance의 기존 위치 및 개별 scale override는 그대로이므로, 기존 맵 간격/내부 Puzzle은 새 크기에 맞춰 다시 배치해야 합니다.

`Changed_BlockA`의 Ceiling은 변경 전부터 volume 밖(Y 9.06~9.24)에 있어 Capture가 실패하는 상태였으므로, 축소 시 cube 상단 안쪽으로 맞췄습니다.

Prefab GUID와 자식 구조를 유지했고, 이전 사용자 제작 block의 내부는 축별 비율로 축소했습니다. 따라서 기존 stair/obstacle 배치는 작은 room에서 재조정이 필요할 수 있습니다. 새 기본 block은 1-unit Connection Anchor를 사용합니다. `Coop > Prototype 2 > Verify Compact Block Dimensions`에서 치수 검사를 다시 실행할 수 있습니다.

기존 20-unit 자동 검증은 `Assets/Tests/LegacyScale` 복사본에 고정했습니다. 검증 Player는 이 이전 크기의 fixture이므로 **새 크기 직접 테스트에는 현재 제작 Scene을 별도 Build**하세요. 이번 변경 전 Backup은 `work/compact-blocks-backup-20261022`에 있습니다. 아래 Prototype 2 최초 검증 기록의 20-unit/40×6×40 수치는 이전 fixture 기준입니다.

## Prototype 2 최초 제작 안내 — 2026-10-22

첨부 Implementation Prompt를 적용했습니다. **완성된 사용자 Stage는 제작하지 않았습니다.** 기존 `Assets/Stage01.unity`, 기존 Block Prefab, `_Recovery` Scene은 작업 시작 Backup과 byte 단위로 동일합니다. 새 Stage 배열은 사용자가 제작 후 연결합니다. 기존 단일 맵은 Stages를 비워 둔 상태로 계속 실행됩니다.

### 새 Prefab과 config

| 경로 (`Assets/` 기준) | 용도 |
|---|---|
| `Prefabs/BasicRoom.prefab` | Floor 및 사방 Boundary Wall을 가진 기본 room |
| `Prefabs/DoorRoom.prefab` | 폭 2 / 높이 3인 작은 출입구가 있는 room |
| `Prefabs/BridgeFloor.prefab` | 벽 없는 bridge/floor block |
| `Prefabs/SpikeFloor.prefab` | 잘린 결과 Collider에만 hazard가 남는 box spike floor |
| `Prefabs/IceFloor.prefab` | SurfaceMotion + Ice Profile이 있는 floor block |
| `Prefabs/Key.prefab`, `Prefabs/Exit.prefab` | BlockAttachment와 OverlapPolicy를 가진 재사용 목표 |
| `Prefabs/StageRoot.prefab` | 비어 있는 Blocks와 Player Start 제작 container |
| `Config/Stage1.asset` ~ `Stage3.asset` | 서로 다른 Stage ID, Grid, Inventory 설정 |
| `Config/BasicCatalog.asset` | finite stock 기본 block 목록 |
| `Config/Ice.asset` | steering 0.2, braking 0.1, acceleration/maxSpeed 1 |

Block volume은 40×6×40이며 pivot 기준 XZ ±20, Y 0~6입니다. Floor/Wall 두께는 0.18입니다. Connection Anchors는 pivot에서 X/Z 방향으로 20 units에 있으며 이 간격으로 배치하면 두 block은 20 units 겹칩니다. Character와 Camera는 확대하지 않았습니다. Door 크기는 기존 Character가 통과할 수 있는 별도 치수입니다. 모든 solid는 axis-aligned Box이며 회전은 0, scale은 양수만 지원합니다. Spike는 clipping과 hazard가 정확히 일치하도록 box로 구성했습니다.

### Inspector에서 조립하는 순서

1. 기존 Coop Map 아래에 `StageRoot.prefab` instance 3개를 놓고 각 `Definition`에 Stage1/2/3 config를 연결합니다. 각 Stage의 `Blocks Root` 아래에 room/floor Prefab을 배치합니다. 서로 다른 Stage는 같은 world 좌표를 사용해도 됩니다. 각 `Player Start`를 유효한 Floor 위에 배치합니다(기본 Floor에서는 Y 약 0.2).
2. 각 Stage에 Key **한 개**와 Exit를 block의 자식으로 넣습니다. BlockAttachment의 Prefab Id는 Key=`key`, Exit=`exit`, Object Id는 같은 block 내에서 고유하게 지정합니다. Transform local pose와 block 소유권은 Capture에서 고정됩니다. Ignore Overlap Suppression을 끄면 높은 Priority block에 가려진 목표가 비활성화됩니다. 켜도 수집, Stage 완료, 명시적 inactive는 무시하지 않습니다.
3. `CoopMapAuthoring.Stages`에 StageRoot 세 개를 진행 순서대로 연결합니다. 기존 Role Camera/Key Light를 그대로 사용합니다. `Stages`가 비어 있으면 기존 Blocks Root/Player Start/Catalog 경로로 실행됩니다. 빈 StageRoot는 완성 맵이 아니므로 block/Key/Exit를 넣기 전에는 validation 오류가 정상입니다.
4. Stage config의 `Grid`에서 Enabled, Step(기본 **20**), Origin, Minimum/Maximum을 설정합니다. 범위는 block 전체 bounds가 아닌 **pivot 위치 제한**입니다. 로드 시 기존 위치를 변경하지 않고, 배치/이동할 때만 절대 좌표를 quantize합니다. 다중 선택은 active pivot 기준으로 Snap하고 나머지 offset을 유지합니다. ±half-step은 origin에서 멀어지는 방향으로 처리합니다.
5. Inventory Mode는 `DefaultCatalog`(Catalog 미지정이면 기존 Resources fallback), `OverrideEntries`(Stage별 Entries), `Empty`(의도적인 빈 재고) 중 선택합니다. Entry의 Enabled, Prefab, Initial Count, Definition Id를 설정합니다. ID는 표시 이름과 별개이며 한번 발급한 뒤 유지하세요. 새 항목은 Inspector에서 ID가 발급됩니다. 기존 DefaultBlockCatalog에도 ID/Enabled를 저장했습니다. Runtime 수량은 asset에 기록하지 않습니다.
6. 일반 Floor의 BlockSolid와 같은 Object에 `SurfaceMotion`을 붙여 Profile을 연결할 수 있습니다. `Config/Ice.asset`에서 steering과 braking을 각각 조정합니다. maxSpeed=1은 정상 속도입니다. Control 중 수평/수직 velocity는 정지 상태로 보관하며 OFF 시 이어집니다. Reset은 두 velocity를 초기화합니다.
7. 원하는 자식 subtree에 OverlapPolicy를 붙일 수 있습니다. Cube clipping 경로는 BlockSolid/BlockGimmick metadata를 전달합니다. 별도 Object는 `BlockAttachment`와 `Assets/Resources/Prototype2AttachmentRegistry.asset`에 등록한 Prefab으로 재생성합니다. 등록하지 않은 임의 Component는 자동 복사되지 않으며, custom script의 상태 동기화는 별도 구현이 필요합니다. nested BlockAttachment는 지원하지 않습니다. 목표가 붙은 owner를 없애는 Undo/회수는 거부합니다.
8. 탐색자는 마우스를 잠근 뒤 E로 Key/Exit를 조사하고 G로 실제 표면에 Ping, F로 Screenshot을 보냅니다. Ping은 target block의 local point를 따라가며 기본 5초 뒤 또는 해당 표면이 제거되면 사라집니다. Host에 내부 mesh를 공개하지 않습니다. Screenshot은 고정된 960×540 PNG이며 이후 배치가 바뀌면 UI에 `촬영 이후 배치 변경`이 표시됩니다.
9. Exit 완료 후 Host Toolbar의 `다음 Stage`로 진행합니다. 마지막 Stage는 SessionComplete가 됩니다. TCP 연결과 Coop Scene은 유지하며 Stage 전환/Reset 때 Key, 재고, velocity, Ping, Screenshot, Undo history를 정리합니다. Control 진입 containing-block 잠금, 잠긴 block의 Priority-only 변경, 몸 관통 시 OFF 거부, 바닥 없는 상태의 OFF/낙하 규칙은 유지했습니다.

### 구현 경로와 설계 선택

- `CoopStageDefinition.cs`, `CoopStageRoot.cs`, `CoopStages.cs`: Stage Capture/전환, StageRunId, source root 보존, 목표 policy와 Host interaction.
- `CoopMapAuthoring.cs`, `BlockAuthoring.cs`, `BlockAttachment.cs`, `AttachedPrefabRegistry.cs`, `OverlapPolicy.cs`: Editor 설정을 snapshot metadata와 registered Prefab으로 전달합니다. 원본 authoring root는 Play에서 숨기고 별도 runtime root에 생성합니다.
- `CoopInventoryRules.cs`, `CoopBlockCatalog.cs`, `CoopInventory.cs`, `CoopPlacementInput.cs`, `CoopUI.cs`: finite stock과 Undo 재사용, stable ID, Stage inventory, 단일 Grid quantization, UI 상태.
- `Geometry.cs`, `SpikeHazard.cs`: 기존 Priority clipping을 유지하면서 최종 Piece에 Surface/hazard/solid ID를 전달합니다. Overlap 예외 solid만 일반 억제를 건너뜁니다.
- `SurfaceMotionProfile.cs`, `SurfaceMotion.cs`, `CoopSurfaceMotor.cs`: 실제 생성 Collider의 ground contact와 수평 velocity 기반 이동. 일반 world 갱신에서는 Teleport하지 않습니다.
- `CoopNetwork.cs`, `CoopRuntime.cs`, `CoopCommunication.cs`: Stage/session/revision/sequence 검사, Ping, Screenshot capture revision, 재접속 복원. Host world authority + Join movement 모델과 기존 PNG/TCP 전송을 재사용했습니다.
- `CoopPrototype2Assets.cs`, `CoopPrototype2Tests.cs`, `CoopPrototype2Verification.cs`: 제작 asset 생성기와 격리 검증. 기존 verification scripts는 새 protocol을 사용하고, 의도적인 테스트 teleport만 poseEpoch를 올리도록 조정했습니다.
- 설계의 ‘몸 관통 edit 자체 거절’보다 명시적 Prompt의 기존 규칙을 우선하여 edit는 허용하고 OFF를 거부합니다. Stage 1/2/3의 실제 Puzzle은 구현 fixture로 대체하지 않았습니다.

### 검증 결과와 실행 위치

| 검사 | 최종 결과 | 근거 |
|---|---|---|
| Unity compile / Windows Development Build | PASS, errors=0 | `Verification/prototype2-build.txt`, Unity Console |
| Prototype 2 Editor 검사 | PASS 35 | `Verification/prototype2-editor.txt` |
| 실제 Player 두 개, TCP 통합 | PASS 79 | `work/Prototype2VerificationPlayer/Verification/prototype2-runtime.txt` |
| 기존 협동 movement/Control/Priority/사진 | PASS 51 | `work/InventoryVerificationPlayer/Verification/coop-verification.txt` |
| 기존 Inventory 두 Player 회귀 | PASS 54 | `work/InventoryVerificationPlayer/Verification/inventory-runtime-verification.txt` |
| Inventory 상태/Layout | PASS 57 | `Verification/inventory-editor-verification.txt` |
| 원본 보존 Play/Stop | PASS 12 | `Verification/inventory-play-verification.txt` |
| Boundary / Render Priority | PASS 69 / 15+9 | `Verification/boundary-verification.txt`, `Verification/render-priority-verification.txt` |
| 기존 모서리 geometry offline 회귀 | PASS 85 | `Verification/prototype2-corners.txt` |

통합 검사는 실제 runtime Preview/이동/Undo, Host/Join geometry hash, 생성 Collider의 Ice/일반/공중 contact, Overlap 예외 활성화, 벽 너머 Key pickup 차단, 중복 수집, Bridge hazard 제거, Ping 추적/TTL, 사진/재접속, 이전 Stage packet 거부, 3회 Stage 완료를 확인했습니다. Ice steering/braking 30/60/120 FPS는 pure motor 계산으로 검사했습니다. 일반 world update와 Control toggle 직후 velocity 보존도 실제 Explorer process에서 확인했습니다.

**미실행/제한:** 실제 마우스 drag·wheel·XYZ 각각을 UI automation으로 다시 조작하지는 않았습니다(공통 경로 코드 및 runtime transaction 검사). 실제 CharacterController를 각각 30/120 FPS로 장시간 주행하는 비교, 다른 PC LAN, packet loss/장시간 성능, 사용자가 앞으로 제작할 Stage의 Puzzle/동선은 미검증입니다. 각 block은 axis-aligned box solid 구성만 지원합니다. Profile 변경이나 Prefab 내부 임의 script 상태 변경을 Play 중 live sync하는 범위는 포함하지 않습니다.

Editor 메뉴 `Coop > Prototype 2 > Run Editor Verification`으로 순수 검사를 다시 실행할 수 있습니다. `Build Isolated Verification Player`는 `work/Prototype2VerificationPlayer/Coop.exe`를 생성하며 사용자 배포 파일을 덮어쓰지 않습니다. 이 Player는 **완성 Stage가 아닌 검증 fixture 전용**입니다. 두 개를 `--host --verify-prototype2 --port 27922`, `--join 127.0.0.1 --verify-prototype2 --port 27922`로 실행하면 자동 검사합니다. Flag 없이 Host/Join으로 실행하면 fixture를 직접 둘러볼 수 있습니다. Fixture Scene은 `Assets/Tests/Prototype2/Prototype2Fixture.unity`입니다.

최소 수동 확인: StageRoot 한 개에 BasicRoom/BridgeFloor를 20 간격으로 배치 → Key/Exit 자식 추가 → config/Stages 연결 → Host/Join 실행 → Control ON에서 Preview와 XYZ 이동 → OFF 후 Key 획득/Exit → 다음 Stage. Ice에서 입력을 놓았을 때 미끄러지고, Control ON/OFF로 momentum이 사라지지 않는지도 확인하세요.

Backup: `work/prototype2-backup-20261022/`에 작업 시작 당시 Assets(.meta 포함), Packages, ProjectSettings, VerificationTools, README, 기존 diff를 보관했습니다. 변경 전체 목록은 `Verification/prototype2-file-manifest.json`입니다. 원본 `Coop.unity` 및 기존 block Prefab은 보존되었고, 기존 검증 fixture와 catalog ID migration만 관련 asset 변경에 포함됩니다. GitHub push/새 배포는 이번 작업에서 수행하지 않았습니다.


## Bootstrap와 Stage Scene — 2026-10-25

시작 Scene은 `Assets/Bootstrap.unity`입니다. 이 Scene의 `GameSessionManager`가 Singleton으로 TCP session을 소유하며, Bootstrap은 Play session 동안 유지됩니다. 기존 `Assets/Stage01.unity`를 첫 Stage로 연결했습니다. Stage01 복사본이나 빈 Stage02/03 Scene은 생성하지 않았습니다.

- `GameSessionManager.Stages`에 **Stage Id(고유)**, Display Name, Scene Path를 순서대로 지정합니다. 예: `Assets/Stage01.unity`. 필요한 Stage Scene을 직접 제작한 뒤 목록에 추가하고 Build Profiles의 Scene List에도 등록하세요. Bootstrap을 Scene List 첫 항목으로 둡니다.
- 각 Stage Scene에는 `CoopMapAuthoring` 하나와 해당 Scene의 Blocks Root, Player Start, Role Camera, Key Light를 둡니다. 새 Scene별 제작에는 `CoopMapAuthoring.Stages`를 비워 두고 해당 Scene의 맵을 사용하면 됩니다. 기존 StageRoot 방식도 이전 테스트/맵 호환용으로 유지됩니다.
- Bootstrap을 열고 Play하면 첫 Stage를 Additive로 로드합니다. **미저장 맵으로 테스트하려면 현재 맵 Scene을 유지한 채 Bootstrap을 Additive로 열고 Play**하세요. 이미 로드된 첫 Stage Scene을 재사용합니다. 단일 Stage Scene만 Play하는 기존 방식은 standalone 호환 모드이며 Bootstrap session 전환을 사용하지 않습니다.
- Scene 전환 시 Host가 transition ID/sequence와 Stage index/ID를 보냅니다. 양쪽 로딩과 Join의 Ready가 확인될 때까지 이동·배치·상호작용을 잠급니다. Host snapshot 적용 후 재개하며, 이전 Scene은 해제합니다. Stage Scene을 active Scene으로 지정해 해당 Scene의 Lighting 설정을 사용합니다.
- `GameSessionManager`와 그 아래 Session Runtime/Player는 Bootstrap에 남습니다. Camera/authoring 참조는 새 Stage로 교체하고, 이전 runtime geometry를 재생성합니다. 연결은 Stage 해제 시 Dispose하지 않고 session 종료 때 정리합니다. Singleton은 Bootstrap 유지 방식이므로 Bootstrap 자체를 외부에서 Single-load로 제거하면 session도 종료됩니다.
- 새 Stage에서는 StageRunId, velocity, 목표, 초기 재고, Undo/Redo, Ping, Screenshot을 새로 시작합니다. 현재 Stage Reset은 Scene/TCP를 다시 열지 않습니다. 재접속은 Host의 현재 Scene/StageRunId와 최신 Screenshot을 복원합니다.
- 기존 BlockGimmick Exit도 Bootstrap 모드에서는 Completed 상태로 전환하므로 `다음 Stage`를 사용할 수 있습니다. 마지막 Stage에서는 SessionComplete로 전환하고 연결은 유지합니다.
- 없는 Scene이나 잘못된 authoring은 전환을 중단하고 오류를 표시합니다. Host 로딩 실패 시 이전 Stage를 유지합니다. 양쪽의 준비를 기다리는 동안 연결이 끊겨도 session 객체를 제거하지 않습니다. 설정/연결을 해결한 뒤 `Retry Stage` 또는 Join 재접속으로 재시도합니다.

주요 구현은 `Assets/Scripts/GameSessionManager.cs`, `CoopSceneSession.cs`이며, 기존 `CoopMapAuthoring`, `CoopRuntime`, `CoopStages`, `CoopNetwork`, `CoopUI`에 연결했습니다. 기존 Prefab의 geometry나 크기·Snap 값은 이번 전환에서 수정하지 않았습니다.

검증 Player는 `Coop > Bootstrap > Build Isolated Network Verification Player`로 생성합니다. 결과 위치는 `work/BootstrapVerificationPlayer/Coop.exe`이며, 두 process를 각각 `--host --verify-bootstrap --port 27925`, `--join 127.0.0.1 --verify-bootstrap --port 27925`로 실행합니다. 이 Build에서만 기존 Prototype2/Inventory fixture Scene을 교대로 사용하도록 Build processor가 설정을 주입합니다. 실제 Bootstrap asset의 Stage 목록을 테스트 목록으로 저장하지 않습니다. 검증 결과는 Player 폴더의 `Verification/bootstrap-runtime.txt`입니다.

작업 시작 당시 디스크상의 Assets/ProjectSettings/README는 `work/bootstrap-backup-20261025`에 백업했습니다. Build나 Scene 전환 테스트에 현재 미저장 맵을 포함하려면 사용자가 원하는 시점에 저장해야 합니다. 자동 검증은 기존 fixture를 사용하므로 새 Stage의 Puzzle 완성도나 다른 PC LAN까지 검증하는 것은 아닙니다.


Bootstrap 최종 검증 결과: Compile/Windows Development Build PASS(errors=0), 두 Player TCP 35 checks PASS, 실제 Bootstrap→Coop Play/Stop 9 checks PASS, 기존 Prototype2 Editor 35/Inventory 57 checks PASS. `Verification/bootstrap-two-player.txt`, `bootstrap-play.txt`, `bootstrap-build.txt`, `bootstrap-file-manifest.json`에 기록했습니다. 두 Player에서는 Singleton 중복 방지, Scene 교체 시 TCP/Player identity 유지, geometry hash 일치, Camera 재연결, 기존 Exit 완료, 현재 Stage Reset, Screenshot 재접속 복원, 오래된 packet 무시, 없는 Scene 실패 및 Retry를 확인했습니다. 전환 도중 실제 회선 단절/다른 PC LAN/장시간 stress는 별도 미검증입니다.

현재 맵의 Block B가 Block A 아래에 있던 계층은 사용자 승인에 따라 Blocks Root의 형제로 정리했으며, A/B/C 순서와 world 위치·크기는 유지했습니다. 작업 전 디스크상의 Coop Scene과 동일한 정상 계층으로 복원했습니다. 새로 추가한 Scene 파일은 Bootstrap 하나뿐입니다.

2026-10-26: 기존 Coop Scene을 Stage01로 이름 변경했습니다. Scene 내용과 .meta GUID는 유지하고 Bootstrap Stage 경로, Display Name, Build 설정과 검증 코드 참조를 갱신했습니다. 기존 Stage Id(coop)는 안정적인 식별자로 유지합니다.

## Block 크기와 Transform Scale — 2026-10-26

기본 Block Prefab의 BlockAuthoring이 붙은 Transform은 BoxCollider Size를 (1, 1, 1)로 정규화했습니다. 부모 Transform의 Scale이 (1, 1, 1)이면 해당 Transform의 Scale이 실제 블럭 영역의 X/Y/Z 크기입니다. BasicRoom, DoorRoom, SpikeBlock은 기존 실제 크기를 보존하여 (30, 20, 30)이며, 자식 벽·바닥·기믹 및 Stage01의 기존 배치를 함께 보정했습니다. 크기는 이 Transform의 Scale로 조정하세요. BoxCollider Size를 다시 바꾸면 Scale과 실제 크기가 달라집니다. Changed_BlockA는 바깥 wrapper가 아닌 BlockAuthoring이 붙은 자식 Transform 기준입니다.

DoorRoom의 현재 문 개구부는 플레이어 폭 0.54 + 0.1 = 0.64, 바닥 상면 기준 높이 1.7 + 0.1 = 1.8입니다. 이후 블럭 전체 Scale을 바꾸면 문도 같은 비율로 변합니다. 기본 Snap 1은 유지합니다.

SpikeBlock 내부 SpikeFloor 인스턴스의 BlockAuthoring은 제거 Override로 정리했습니다. 원본 SpikeFloor Prefab의 BlockAuthoring은 유지합니다. 내부 가시 25개를 포함해 하나의 SpikeBlock으로 Capture되며, Catalog 등록과 맵 범위 검증을 통과했습니다. 내부 Transform에는 부모 Scale이 적용되므로 local Scale은 world 크기와 다릅니다. LegacyScale 테스트 fixture는 이전 데이터 호환 검증용으로 유지합니다.

Unity 6000.6.0f1의 별도 복제 프로젝트에서 geometry 보존, 실제 CharacterController 문 통과 및 문 옆 벽 충돌, 회귀 검사와 Windows Build, 두 Player의 Bootstrap/Stage 전환 TCP 검사(35개)를 통과했습니다. 결과는 로컬 Verification/UnitScale-77a8f5b에 있습니다. Unity 내부 SearchDatabase 예외는 별도 기존 문제로 남아 있으며, 이번 변경이 Editor crash 해결을 의미하지는 않습니다.

## Scene별 Key/Exit 조건

Stage별 Scene 방식에서는 CoopMapAuthoring의 Require Key를 켜면 Key 획득 후에만 Exit으로 완료됩니다. 기존 Scene 호환을 위해 기본값은 OFF입니다. ON일 때는 Blocks Root 아래의 블럭 자식으로 활성 Key(BlockAttachment) 정확히 1개와 Exit 1개 이상이 필요하며 Validate Map에서 누락/중복을 검사합니다. Stages 목록을 사용하는 기존 방식은 Stage Definition의 Require Key를 따릅니다.

Key/Exit은 소유 블럭의 상대 위치로 저장되므로 블럭 이동 및 Undo/Redo에 함께 따라갑니다. TCP snapshot에서도 같은 위치를 전달하며, 상호작용은 이동 후 위치에서 검사합니다. 이미 획득한 Key는 Undo로 복원되지 않습니다. 플레이어가 포함되어 잠긴 블럭은 기존 이동 잠금 규칙을 그대로 따릅니다.

Solid Material은 Assets/Materials/Solid.mat에 두고 Resources/CoopRenderAssets.asset의 Solid 참조로 로드합니다. 파일 경로가 바뀌어도 GUID를 보존하면 참조가 유지됩니다. Material 자체를 삭제하면 해당 참조를 다시 지정해야 합니다.

검증: Unity 6000.6.0f1 격리 프로젝트에서 Scene 설정 10개, 실제 Play Mode 블럭 이동/상호작용 및 TCP snapshot 송수신·수신 적용 19개, 렌더 우선순위 회귀 15개 통과. 두 별도 Player의 전체 Stage 전환 검사는 이번 변경에서 재실행하지 않았습니다. 현재 편집 중인 Scene은 자동 저장하거나 교체하지 않았습니다. 설정 검사는 Coop > Verification > Scene Key and Exit Settings 메뉴에서 실행할 수 있습니다.

현재 맵을 플레이할 실행 파일은 Coop > Bootstrap > Build Current Stage Player로 생성합니다. 저장된 Bootstrap의 GameSessionManager.Stages 목록을 읽고 각 Scene의 CoopMapAuthoring 검증 후 work/StagePlayer/Coop.exe에 Build합니다. 미저장 Scene이 있으면 먼저 저장하라는 오류로 중단하며, 검증용 Stage로 교체하지 않습니다. 네트워크 자동 검사용 별도 맵 Build는 Coop > Bootstrap > Verification Only > Build Test Maps Player로 옮겼습니다. 이 실행 파일은 현재 Stage 플레이용이 아닙니다.

## 플레이 테스트 수정 — 2026-10-26

겹침 통로는 두 방의 공통 내부 범위에서만 열도록 변경했습니다. 외곽 벽 두께 영역을 함께 잘라내던 틈을 보존하고, 동일 위치에서는 기존 우선순위 소유권을 유지합니다. 블럭 원본의 Transform/Scene 배치는 변경하지 않습니다.

Host 카메라: WASD로 수평 이동, Shift로 빠르게 이동합니다. 기존 우클릭 회전/가운데 버튼 이동도 유지합니다. 텍스트 입력, UI 위, 블럭 드래그, 배치 Preview, Ctrl/Alt 단축키 중에는 WASD 이동을 차단합니다. 선택 블럭이나 탐색자의 몸은 움직이지 않습니다.

SpikeFloor의 Floor에도 SpikeHazard가 적용되어 일반 바닥 접촉도 Reset됩니다. Control OFF에서 최종 생성된 위험 Collider와의 접촉을 기준으로 판정하며, 다른 블럭 우선순위에 의해 제거된 영역에는 위험 판정이 없습니다.

검증 결과는 Verification/PlaytestFixes에 있습니다. 겹침 관련 74개 검사, 기존 경계 67개/렌더 15개 회귀 검사, Play Mode의 Key/Exit·카메라 이동·바닥 위험 판정 32개 검사를 통과했습니다. 화면에서 실제 WASD 조작 감각과 사용자가 제보한 위치를 재플레이하는 확인은 별도입니다.

현재 Stage01의 Windows Build 성공(errors=0). 새 Build 두 process를 실제 TCP로 연결하여 블럭 3개, geometry 일치 및 Host revision acknowledgment를 확인했습니다. 실행 파일: work/StagePlayer/Coop.exe.

## URP 전환 — 2026-10-27

이 프로젝트는 URP를 기본 Render Pipeline으로 사용합니다. Graphics와 모든 Quality Level은 Assets/Settings/Rendering/CoopURP.asset을 참조합니다. 기존 Material 12개는 GUID와 색상을 유지하며 Lit/Unlit Shader로 전환했고, Runtime 색상과 Exit 상태 표시는 _BaseColor를 사용합니다. LineRenderer는 vertex color를 지원하는 URP Particles/Unlit Material을 사용합니다.

Prefab과 Scene의 배치/크기/Collider 데이터 및 겹침 Geometry 로직은 변경하지 않았습니다. Coop > Verification > URP Assets and Geometry에서 Pipeline/Material과 경계·겹침·Priority·Key/Exit 회귀 검사를 실행할 수 있습니다. 실제 GPU 렌더 검증에서는 동일 위치 두 블럭의 Priority 반전, 외곽선 색상, Exit 상태 색상 및 생성 fragment와 Collider 일치를 확인했습니다. 로컬 검증 결과는 Verification/URP에 있습니다.

원본 프로젝트에서도 Unity 6000.6.0f1 import 및 회귀 검사, Windows Build(errors=0)를 완료했습니다. work/StagePlayer/Coop.exe의 두 process를 TCP로 연결하여 Stage01 블럭 3개와 geometry 일치, Host revision acknowledgment를 확인했습니다. 기존 Prefab/Scene 25개는 파일 hash가 변경 전과 같습니다.

## Stage Scene List 자동 등록

Bootstrap의 GameSessionManager.Stages에 Stage Id, Display Name, Scene Path를 입력하고 Scene을 저장하면, 저장된 Stage Scene이 Build Profiles의 공통 Scene List에 자동 추가됩니다. 현재 활성 Build Profile이 별도 Scene List를 사용하면 그 목록에도 반영됩니다. 등록된 Stage는 활성화하고 Bootstrap을 첫 번째로 유지하며, 기존의 다른 Scene 항목은 삭제하지 않습니다.

Editor 시작/스크립트 reload, Scene 저장 및 Project 변경 후에 동기화하며, Play 또는 Build 중에는 자동 변경하지 않습니다. 필요하면 Coop > Bootstrap > Sync Stage Scene List로 즉시 실행할 수 있습니다. Scene 파일만 생성한 경우에는 자동으로 Stage가 되지 않습니다. Bootstrap에 경로를 등록하고 저장해야 하며, 존재하지 않는 경로는 경고 후 건너뜁니다. Scene List 등록은 맵 내용이나 미저장 Scene을 수정하지 않습니다. Build Current Stage Player의 기존 맵 유효성 검사는 그대로 유지됩니다.

## 블럭 90° 회전

BlockAuthoring과 부모/BlockSolid의 90° 단위 회전을 지원합니다. Collider center와 크기를 world 축에 맞춰 Capture하며, SolidRole은 소유 블럭의 로컬 방향으로 지정합니다. 예를 들어 블럭을 뒤집으면 기존 Ceiling이 world Floor가 되어 바닥 유지 규칙을 적용받습니다. 자식 BlockSolid만 회전하면 역할은 자동으로 재지정하지 않으므로 소유 블럭 기준의 올바른 SolidRole을 선택하세요.

회전은 Editor 제작 시 Capture되어 Host snapshot으로 전달됩니다. Runtime에서 블럭을 회전하는 입력 기능은 추가하지 않았습니다. 45° 등 비직각 회전, 부모를 포함한 음수/0 Scale, 부착 Prefab을 position/rotation/scale로 재현할 수 없는 shear는 검증에서 차단합니다. 양수 비균일 Scale과 90° 회전 조합은 지원합니다. Key/Exit의 위치·방향·크기와 블럭 이동 시 상대 위치는 유지됩니다.

검증 메뉴: Coop > Verification > Quarter Turn Blocks. 로컬 결과: Verification/QuarterTurns.

Unity 6000.6.0f1 검증: 회전·예외 조건 1,196개 및 기존 경계/외곽 seam/Priority/Key·Exit 회귀 검사를 통과했습니다. 실제 Stage01→Stage02 전환에서 singleton과 TCP 연결 유지, Host/Join geometry 일치, 생성 Collider 범위와 URP 렌더링을 확인했습니다. 검증 시 사용한 Scene/Prefab 파일은 변경 전과 동일합니다.

Inventory에서 새 블럭을 배치할 때 Prefab의 BlockAuthoring.Priority를 사용합니다. 같은 Priority의 마지막 기존 블럭 뒤부터 검색하여, 더 낮은 Priority의 첫 블럭 앞에 삽입합니다. 해당 위치가 없으면 마지막에 추가합니다. Host가 조정한 기존 블럭들의 상대 순서는 재정렬하지 않습니다. Prefab 변경은 다음 Play/새 Build에서 Capture되며 진행 중 세션의 기존 snapshot에 소급 적용하지 않습니다.

Priority 숫자는 초기 Scene 순서와 새 Inventory 블럭의 삽입 위치를 정할 때만 사용합니다. 초기 동률은 Hierarchy 순서, 추가 동률은 기존 배치 순서를 유지합니다. 이후 Host의 수동 순서 변경은 Runtime order에만 저장되며, 겹침/렌더링/Undo/Redo/동기화는 이 order를 사용합니다. 수동 순서를 Priority 숫자로 자동 재정렬하거나 Prefab Priority를 변경하지 않습니다. 수동 순서와 숫자 순서가 충돌하면 기존 순서와 동률 블럭의 선행 순서를 보존합니다.

배치자 카메라는 WASD 수평 이동과 Q 하강/E 상승을 지원합니다. 기본 10 units/s, Shift 25 units/s이며 동시 입력의 대각선 속도는 제한합니다. 상하 이동은 world Y축 기준이고 블럭이나 탐색자의 위치를 바꾸지 않습니다. UI 위/좌표 입력/블럭 드래그/배치 Preview/Ctrl·Alt 단축키 중에는 카메라 키 이동을 차단합니다.
