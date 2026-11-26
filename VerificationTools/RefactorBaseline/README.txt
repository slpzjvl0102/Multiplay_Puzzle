Refactor Baseline (코드 구조 개선용 안전망)

목적
- 코드 구조를 바꿔도 게임 결과가 같은지 확인합니다.
- Stage01~Stage03(Assets/StageNN.unity)을 Editor에서 additive로 열어 Capture한 뒤,
  다음 결과를 hash로 기록하고 비교합니다. Scene은 저장하지 않고 닫습니다.
  1. priority clipping 결과 Piece 목록 (owner, shell, face, box, 색, solidId, hazard, surface)
  2. 외곽 모서리 선 (CoopRenderPriority.Edges)
  3. Rebuild가 만들어야 하는 piece 객체 (위치, 크기, layer, renderer 표시, 색 override) - 배치자/탐색자 각각
  4. Inventory 배치 / Undo 복원 순수 규칙 scenario 결과
- stageRunId, 새 블럭 GUID처럼 매번 바뀌는 값은 제외합니다.

사용 순서
1. 기준 코드에서 Unity 메뉴 Coop > Verification > Refactor Baseline > Record
   -> 이 폴더의 stage-signatures.json 생성
2. 구조 변경 후 Coop > Verification > Refactor Baseline > Verify
   -> Verification/refactor-baseline.txt 에 PASS/FAIL 개수 기록
   (이후 단계에서 추가한 동등성 검사도 함께 실행됩니다)

주의
- Play Mode가 아닐 때 실행하세요.
- 이 검사는 Play Mode 동작(입력, 물리, TCP)을 대신하지 않습니다.
  기존 Coop > Tests / Coop > Verification 메뉴와 --verify-* 격리 Player 검사를 함께 돌려야 합니다.
