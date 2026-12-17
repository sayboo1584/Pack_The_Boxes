# Pack The Boxes

3D 창고에서 주문을 확인하고, 물품을 상자에 담고, 봉인한 상자를 지정된 출고 구역으로 보내는 게임입니다. 주문 품목과 수량, 배송지가 모두 맞으면 매출이 올라갑니다. 물품이나 상자의 손상은 정산 금액에 반영됩니다. 솔로로 진행하거나 방 코드를 공유해 최대 4명이 함께 일할 수 있습니다.

이 문서는 `main`의 [기준 커밋 `2f4ec1d`](https://github.com/sayboo1584/Pack_The_Boxes/commit/2f4ec1d7fadce4a67769a684af0bb6f87e40b269)를 기준으로 정리했습니다.

## 실행

1. Unity Hub에서 이 폴더를 프로젝트로 추가하고 **Unity 6.3 LTS `6000.3.11f1`**로 엽니다. 정확한 버전은 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)에 기록돼 있습니다. [Unity 다운로드](https://unity.com/releases/editor/whats-new/6000.3.11f1)
2. 패키지와 에셋 가져오기가 끝나면 Project 창에서 **`Assets/Scenes/GameScene.unity`**를 엽니다. 빌드에도 이 씬이 등록돼 있습니다. [GameScene.unity](Assets/Scenes/GameScene.unity) · [빌드 씬 목록](ProjectSettings/EditorBuildSettings.asset)
3. 상단 **▶ Play**를 누르고 **솔로 · 새 게임**을 선택합니다. 호스트와 참가자 기능은 Unity Gaming Services와 Relay로 연결됩니다. [멀티플레이어 서비스 설정](https://docs.unity.com/en-us/mps-sdk/install-and-upgrade)

새 PC에서 저장소를 받을 때는 Git LFS를 설치한 다음 아래 명령을 실행합니다. 이미 클론했다면 프로젝트 폴더에서 `git lfs pull`을 실행합니다. [Git LFS 설치 안내](https://docs.github.com/en/repositories/working-with-files/managing-large-files/installing-git-large-file-storage?platform=windows)

```powershell
git clone https://github.com/sayboo1584/Pack_The_Boxes.git
cd Pack_The_Boxes
git lfs pull
```

이 작업 폴더에서는 첫 가져오기 중 Unity가 무시한 아이콘 폴더의 `.meta` 파일 3개를 고쳤습니다. 줄바꿈으로 분리된 `guid:`와 값을 한 줄로 합쳤으며 기존 GUID를 사용했습니다. [Interface/Icons.meta](Assets/PackTheBoxes/Content/Interface/Icons.meta) · [ItemIcons.meta](Assets/PackTheBoxes/Content/ItemIcons.meta) · [Concepts.meta](Assets/PackTheBoxes/Content/ItemIcons/Concepts.meta)

이 PC의 `6000.3.11f1`에서 C# 컴파일과 `GameScene`의 Play 모드, 메인 메뉴의 **솔로 · 새 게임** 버튼 표시를 확인했습니다. 첫 가져오기 로그에 Blender 미설치로 인한 `.blend` 원본 파일 오류가 한 건 있었지만, 게임 씬에서 해당 파일을 참조하지 않아 메인 메뉴 실행은 완료됐습니다. [캐릭터 Blender 원본](<Assets/Characters/Characters Blend.blend>)

## 첫 주문 처리

1. `E`로 입고 레버를 작동시키면 물품 공급과 타이머가 시작됩니다. `Tab`으로 전체 주문의 품목, 수량, 배송지를 확인합니다.
2. 상자 선반을 조준해 `E`로 빈 상자를 꺼내고, 평평한 바닥을 보고 `Q`로 상자를 놓습니다.
3. `E`로 물품을 줍고, 상자 안을 조준해 좌클릭을 눌렀다 놓아 물품을 넣습니다. `1`~`8` 또는 마우스 휠로 사용 가능한 가방 슬롯을 선택합니다.
4. 상자를 조준해 `F`로 봉인합니다. 이미 봉인한 상자에 `F`를 누르면 다시 열 수 있습니다.
5. 봉인된 상자를 주문에 맞는 `NORTH`, `SOUTH`, `WEST` 출고 구역으로 보내고 매출 표시를 확인합니다.

| 조작 | 키 |
| --- | --- |
| 이동, 달리기, 점프 | `WASD`, `Shift`, `Space` |
| 물품 줍기, 선반과 레버 조작 | `E` |
| 선택한 상자 놓기 | `Q` |
| 상자 봉인과 재개봉 | `F` |
| 던지기 | 좌클릭을 눌러 힘을 모은 뒤 놓기 |
| 전체 주문 보기, 메뉴 | `Tab`, `Esc` |

Unity 에디터나 Development Build에서는 솔로 기준으로 입고 후 `F9`를 눌러 첫 주문에 맞춰 봉인된 상자를 받을 수 있습니다. `F10`은 매출을 $100 올려 교대 전환과 마감을 빠르게 확인하는 데 쓸 수 있습니다. [전체 입력 처리](Assets/PackTheBoxes/Runtime/LocalWorker.cs) · [개발용 조작](Assets/PackTheBoxes/Runtime/ShiftController.cs#L342)

## 교대와 저장

| 교대 | 솔로 제한 시간 | 기본 매출 목표 |
| --- | ---: | ---: |
| [Day 1](Assets/PackTheBoxes/Content/Shifts/DayOne.asset) | 4분 30초 | $240 |
| [Day 2](Assets/PackTheBoxes/Content/Shifts/DayTwo.asset) | 5분 15초 | $405 |
| [Day 3](Assets/PackTheBoxes/Content/Shifts/DayThree.asset) | 6분 | $630 |

제한 시간이 끝나거나 마감 레버를 작동시키면 당일 매출로 결과를 판정합니다. 성공하면 다음 날 준비 단계로 넘어갑니다. 준비 중에는 상자 재고를 채우고 가방 슬롯을 확장할 수 있습니다. 협동 플레이의 목표 매출은 인원에 따라 증가합니다.

솔로와 호스트 캠페인은 `Application.persistentDataPath/Campaigns`에 각각 `solo.json`과 `hosted.json`으로 저장됩니다. **근무 중 메뉴로 나간 뒤 이어하면 그날 입고 직전으로 돌아갑니다.** 보유금, 상자 재고, 주문, 가방 구매 기록을 체크포인트에서 복원합니다. [저장 파일과 검증](Assets/PackTheBoxes/Runtime/CampaignStore.cs) · [캠페인 저장과 상점](Assets/PackTheBoxes/Runtime/ShiftCampaign.cs)

## 어디를 수정하면 되는지

| 작업 | 파일 |
| --- | --- |
| 메뉴에서 솔로 시작 또는 방 만들기 | [WarehouseEntry.cs](Assets/PackTheBoxes/Runtime/WarehouseEntry.cs) |
| 조작과 상호작용 | [LocalWorker.cs](Assets/PackTheBoxes/Runtime/LocalWorker.cs), [WorkerActions.cs](Assets/PackTheBoxes/Runtime/WorkerActions.cs) |
| 상자 내부 판정, 봉인, 출고 | [Carton.cs](Assets/PackTheBoxes/Runtime/Carton.cs), [DeliveryOrders.cs](Assets/PackTheBoxes/Runtime/DeliveryOrders.cs) |
| 입고 레버, 제한 시간, 할당량, 교대 전환 | [ShiftController.cs](Assets/PackTheBoxes/Runtime/ShiftController.cs) |
| 상호작용 안내와 HUD | [WarehouseHud.cs](Assets/PackTheBoxes/Runtime/WarehouseHud.cs), [WarehouseSettings.asset](Assets/PackTheBoxes/Resources/PackTheBoxes/WarehouseSettings.asset) |
| 협동 방 생성, 참가, 입장 허용 | [OnlineRoom.cs](Assets/PackTheBoxes/Runtime/OnlineRoom.cs) |

## 이어서 할 작업

1. **솔로 Day 1을 처음부터 한 번 돌립니다.** 정상 출고 시 매출 증가, 잘못된 배송지에서 오배송 표시, `F`로 봉인 재개봉, 할당량 달성 시 Day 2 전환, 미달 시 실패와 재시작, 근무 중 나간 뒤 체크포인트 복원을 확인합니다. 단축키로 넘기기 전에 상자 한 개는 손으로 포장해 보세요.
2. **첫 주문의 조작 안내를 추가합니다.** 기존 HUD 힌트에 주문 확인, 빈 상자 놓기, 물품 담기, 봉인, 출고를 순서대로 붙입니다. 처음 해보는 사람이 별도 설명 없이 정상 출고 1건을 처리하면 완료입니다.
3. **Day 에셋의 수치를 조정합니다.** 첫 출고까지 걸린 시간과 교대 마감 매출을 기록하고 [Day 1](Assets/PackTheBoxes/Content/Shifts/DayOne.asset)의 시간, 목표, 주문 조합부터 조정합니다. 기존 저장을 유지하면서 주문 배열 순서를 바꾸려면 저장 방식도 함께 검토합니다. 현재 체크포인트가 주문을 배열 인덱스로 저장하므로 순서를 바꾸면 이어하기에서 다른 주문을 가리킬 수 있습니다. [주문 저장과 복원](Assets/PackTheBoxes/Runtime/DeliveryOrders.cs#L76)
4. **협동을 이어서 확인합니다.** 호스트 1명과 참가자 1명으로 방 코드 참여, 같은 상자를 동시에 집거나 봉인하는 경우, 입고 후 참여 제한, 참가자 퇴장, 호스트 이어하기를 확인합니다.
