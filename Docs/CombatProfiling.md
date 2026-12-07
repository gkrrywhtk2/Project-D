# 전투 프로파일 기준 기록

## 측정 조건

- 2026-12-06, Unity 6000.3.13f1 macOS 편집기 Play 모드, Apple M5 CPU/GPU. Game View 1460 × 1060, VSync 0, targetFrameRate -1.
- 노말 다이스 10개와 폭탄 다이스 10개, Bud Fire 30마리와 Walker Mushroom 30마리. 다이스 눈금은 1~6으로 반복 배치했다.
- 개체 수를 유지하도록 몬스터 데이터의 **런타임 복사본만** 체력 100000, 공격력 0으로 설정했다. 이동속도와 주사위 데이터는 기존 값을 사용했다.
- 이동 시나리오는 몬스터를 방어선 밖으로 되돌린 직후 240프레임을 Unity Profiler의 CPU·Physics2D·Memory 모듈로 캡처했다. 첫 프레임을 제외한 239프레임을 집계했으며 딥 프로파일은 사용하지 않았다.
- 하나의 편집기 캡처 비교이므로 하드웨어 성능 보장이나 빌드 성능 목표가 아니다. 편집기 UI, 렌더링, 다른 프로세스와 프로파일러 자체의 비용이 포함된다. 배포 대상 PC의 빌드에서 다시 측정해야 한다.

## 결과: 이동 시나리오

| 항목 | 변경 전 | 변경 후 |
| --- | ---: | ---: |
| CPU 프레임 중앙값 | 3.315 ms | 2.765 ms |
| CPU 프레임 p95 | 4.213 ms | 3.808 ms |
| `MonsterUnit.Update` 프레임당 평균 | 0.580 ms | 0.347 ms |
| `Physics2D.SyncTransformChanges` 호출 | 14,380회 | 273회 |
| 물리 동기화 프레임당 평균 | 0.258 ms | 0.079 ms |
| `DiceUnit.Update` 관리 메모리 할당 프레임당 평균 | 약 748 B | 0 B |
| 전체 GC 할당 프레임당 평균 | 10,732 B | 9,974 B |

동기화 호출에는 폭발 판정 등 다른 호출도 포함된다. 전체 GC 수치에는 편집기 `OnGUI` 등의 할당이 포함되며, 위 수치만으로 게임 빌드의 GC 할당을 단정할 수 없다. 단일 캡처의 프레임 시간은 편차가 있으므로 변경 전후 비교를 여러 번 반복하는 것이 좋다.

풀 확인 시 폭발 이펙트 동시 사용량이 최대 10개였고, 초기 4개에서는 추가 생성이 6회 발생했다. 초기 준비 수를 12개로 올린 뒤 같은 20개 다이스·60마리 시나리오에서 최대 10개 사용, 추가 생성 0회를 관찰했다. 몬스터는 종류별 초기 4개라 시나리오의 60마리를 처음 채우는 동안 52회 추가 생성되었으며, 웨이브별 실제 규모가 정해지면 SO의 풀 크기를 조정해야 한다.

## 같은 시나리오 실행

Unity Pipeline CLI가 연결된 편집기에서 메인 씬을 열고 Play 모드로 들어간 다음, 프로젝트 루트에서 아래 명령을 실행한다. 시나리오 스크립트는 **현재 Play 세션의** 기존 주사위·몬스터를 잠시 비활성화하고 측정용 개체를 생성한다. 편집 중인 씬이나 SO는 수정하지 않으며, Play를 종료하면 측정용 개체가 사라진다. 반복할 때마다 Play를 종료하고 다시 시작한다.

```bash
unity command editor.playmode start
# 편집기의 도메인 재로딩이 끝나고 Play 모드가 시작될 때까지 기다린다.
unity command script eval --file Tools/Profiling/SetupCombatScenario.cs
# 소환 연출이 끝난 뒤 이동 상황으로 재배치한다.
unity command script eval --file Tools/Profiling/ResetMovingScenario.cs
unity command diagnostics profiler_record --frames 240 --areas CPU,Physics2D,Memory --output-path Temp/ProjectDMoving.data
unity command diagnostics profiler_record_status
# completed가 된 후 기록을 열고 반환된 sessionId로 요약한다.
unity command diagnostics profiler_session --capture Temp/ProjectDMoving.data --confirm true
unity command diagnostics profiler_summary --session <sessionId>
unity command editor.playmode stop
```

프로파일러 캡처를 새로 시작하거나 여는 과정에서 편집기 프로파일러의 현재 기록이 교체된다. 필요한 기존 캡처가 있다면 먼저 저장한다.
