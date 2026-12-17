using UnityEngine;

namespace PackTheBoxes
{
    [CreateAssetMenu(menuName = "Pack the Boxes/Warehouse Settings")]
    public sealed class WarehouseSettings : ScriptableObject
    {
        [Header("Main menu")]
        public string title = "PACK THE BOXES";
        public MainMenuView mainMenuPrefab;
        public WarehouseAudioSettings audioSettings;
        public string quitGameLabel = "게임 종료";
        public string soloContinueLabel = "솔로 이어하기";
        public string hostContinueLabel = "호스트 이어하기";
        public string soloLabel = "솔로 플레이";
        public string hostLabel = "호스트로 플레이";
        public string joinLabel = "팀에 참가";
        public string joinCodeLabel = "참가 코드";
        public string joinCodePlaceholder = "코드를 입력하세요";
        public string connectLabel = "참가하기";
        public string backLabel = "돌아가기";
        public string leaveRoomLabel = "방 나가기";
        public string copyCodeLabel = "코드 복사";
        public string codeCopied = "참가 코드를 복사했습니다.";
        public string connectionPending = "연결 중…";
        public string closingRoom = "방을 나가는 중…";
        public string connectionFailed = "방에 연결하지 못했습니다.";
        public string connectionLost = "방의 연결이 종료되었습니다.";
        public string roomReady = "대기실 · 참가 인원";
        public string lobbyTitle = "창고 대기실";
        public string enterCodeStatus = "호스트에게 받은 코드를 입력하세요.";
        public string controlsLabel = "WASD 이동 · Shift 달리기 · Space 점프 · Esc 메뉴";

        [Header("Online")]
        public GameObject[] networkPrefabs = System.Array.Empty<GameObject>();

        [Header("Workshop")]
        public string startWorkLabel = "작업 시작";
        public string startingWork = "창고에 들어가는 중…";
        public string workUnavailable = "창고의 작업자 또는 물품 프리팹을 불러오지 못했습니다.";
        public string pickupPrompt = "E  줍기";
        public string weightLabel = "운반 무게";
        public string conditionLabel = "상태";
        public string stockSuffix = "개";
        public string shelfTakePrompt = "E  선반에서 가져오기";
        public string packPrompt = "F  포장하기";
        public string openPrompt = "F  다시 열기";
        public string packInProgress = "포장 중…";
        public string sealedLabel = "포장 완료";
        public string noSlotMessage = "가방에 빈 자리가 없습니다.";
        public string emptyCartonMessage = "박스에 먼저 물건을 넣어 주세요.";
        public string protrudesMessage = "박스 밖으로 나온 물건이 있습니다.";
        public string overlapMessage = "물건이 겹쳐 박스를 닫을 수 없습니다.";
        public string nestedCartonMessage = "박스 안에 다른 박스가 걸려 있습니다.";
        public string placementMessage = "가까운 평평한 바닥을 조준해 박스를 놓으세요.";
        public string loadedCartonMessage = "안에 물건이 있습니다. 포장하거나 물건을 꺼내세요.";
        public string openedMessage = "박스를 다시 열었습니다.";
        public GameObject workerPrefab;
        public WarehouseHud hudPrefab;
        [Tooltip("Networked stock state for the Carton Shelf in GameScene.")]
        public GameObject shelfPrefab;
        public GameObject[] cartonPrefabs = System.Array.Empty<GameObject>();
        public GameObject[] itemPrefabs = System.Array.Empty<GameObject>();
        [Min(0.1f)] public float carryReferenceKg = 20f;
        [Min(0.1f)] public float sixSlotCarryKg = 30f;
        [Min(0.1f)] public float eightSlotCarryKg = 40f;

        internal float CarryReference(int slots) => slots >= 8 ? eightSlotCarryKg :
            slots >= 6 ? sixSlotCarryKg : carryReferenceKg;
        [Min(0.1f)] public float pickupReach = 3.2f;
        public WorkerThrowMotion throwMotion;
        [Min(0.05f)] public float throwChargeSeconds = 0.85f;
        [Min(0.1f)] public float shortThrowSpeed = 1.3f;
        [Min(1f)] public float fullThrowSpeed = 15f;
        [Header("Thrown item knockdown")]
        public bool enableThrownItemKnockdown = true;
        [Min(0.1f)] public float knockdownSeconds = 1.5f;
        [Min(0f)] public float knockdownMinSpeed = 4f;
        [Header("Punch")]
        [Min(.2f)] public float punchCooldown = .42f;
        [Min(.2f)] public float punchReach = 1.75f;
        [Min(.01f)] public float punchRadius = .12f;
        [Min(0f)] public float punchImpulse = 5.2f;
        [Min(0f)] public float punchSpeedGain = 5.8f;

        [Header("Throw stamina")]
        [Min(0.1f)] public float throwBaseCost = 8f;
        [Min(0f)] public float throwCostPerKg = 1.2f;

        [Header("Daily shift")]
        public ShiftDefinition dayOne;
        public GameObject shiftPrefab;
        public string intakeStation = "입고 레버";
        public string rerollStation = "주문 갱신";
        public string ordersTitle = "배송 주문";
        public string closeStation = "교대 마감";
        public string stationPrompt = "E  작동";
        public string waitingForIntake = "천장 입고구 옆 레버를 당기세요.";
        public string runningInstruction = "주문에 맞춰 포장하고 배송지 벨트에 올리세요.";
        public string shiftPassed = "교대 성공 · Esc 메뉴";
        public string shiftFailed = "할당량 미달 · 게임 오버 · Esc 메뉴";
        public string quotaTitle = "일일 할당량";
        public string quotaReached = "할당량 달성!";
        public string itemUnavailable = "이 물건은 이미 이동했어요.";
        public string packingChanged = "다른 작업자가 이 박스를 처리 중이에요.";
        public string receiptDamageFormat = "손상 -${0}";
        public string shiftReportPassed = "교대 성공";
        public string shiftReportBreakdown = "정상 {0}건   오배송 {1}건   손상 -${2}";
        public string walletLabel = "팀 보유금";
        public string orderWaiting = "주문 대기";
        public string newOrderTag = "NEW!";
        public string ordersHint = "Tab  전체 주문";
        public string receiptPaid = "정상 출고";
        public string receiptWrongRoute = "오배송 · 배송지 불일치";
        public string receiptWrongCargo = "오배송 · 품목 또는 수량 불일치";
        public string noticeIntake = "입고 시작";
        public string noticeRerolled = "배송 주문을 갱신했습니다.";
        public string noticeRerollWait = "배송 주문 갱신을 기다려 주세요.";
        public string noticeBeginIntake = "입고 레버를 먼저 당겨 주세요.";
        public string noticeEndConfirm = "할당량 미달입니다. 4초 안에 E를 다시 누르면 마감합니다.";

        [Header("Campaign")]
        [Min(0)] public int startingWallet = 150;
        [Header("Intake")]
        [Range(1, 8)] public int intakeBatchSize = 4;
        [Range(1, 8)] public int onlineIntakeBatchSize = 3;
        [Min(.05f)] public float intakeBatchInterval = .17f;
        [Range(12, 120)] public int intakeProtectedBudget = 56;
        [Min(.4f)] public float intakeDropRadius = 2.30f;
        [Range(3f, 15f)] public float intakeMaximumFallSpeed = 5.8f;

        [Header("Later shifts")]
        public ShiftDefinition dayTwo;
        public ShiftDefinition dayThree;
        [Min(0)] public float quotaPerExtraWorker = .45f;
        public string newSoloLabel = "솔로 · 새 게임";
        public string newHostLabel = "호스트 · 새 게임";
        public string continueSoloFormat = "솔로 이어하기 · Day {0} 입고 전";
        public string continueHostFormat = "호스트 이어하기 · Day {0} 입고 전";
        public string unavailableSave = "이어할 수 있는 준비 저장이 없습니다.";
        public string saveFailure = "저장에 실패했습니다. 마지막 저장 시점: {0}";
        public string noCheckpoint = "없음";
        public string campaignCleared = "Day 3 완료 · 캠페인 성공 · Esc 메뉴";
        public string prepAgain = "상점 이용 및 팀 합류 가능 · 준비가 끝나면 입고 레버를 당기세요.";
        public string workMenuTitle = "근무 메뉴";
        public string resumeWorkLabel = "계속하기";
        public string leaveWorkLabel = "메인 메뉴로";
        public string restartWorkLabel = "다시하기";
        public string restartConfirmation = "현재 진행을 초기화하고 Day 1부터 다시 시작할까요?";
        public string restartTeamConfirmation = "팀 전체의 진행을 초기화하고 Day 1부터 다시 시작할까요?";
        public string restartSaveFailed = "새 Day 1을 저장하지 못했습니다. 현재 진행을 계속할 수 있습니다.";
        public string rewindNotice = "근무 중 나가면 그날 입고 전으로 돌아갑니다.";

        [Header("Supply shop")]
        public string shopTitle = "보급 상점";
        public string shopOpenPrompt = "E  상점 열기";
        public string shopClosed = "상점은 입고 전에 이용할 수 있습니다.";
        public string shopCartonFormat = "{0}  ·  {1}개 남음";
        public string shopBuyFormat = "${0}  구매";
        public string shopBagFormat = "개인 가방  ·  {0}칸";
        public string shopStockHint = "재고가 0개인 박스를 50개씩 보급합니다.";
        public string shopInStock = "재고 있음";
        public string shopCurrentBag = "현재 장착";
        public string shopLockedBag = "이전 등급 필요";
        public string shopNoMoney = "팀 보유금이 부족합니다.";
        public string shopPurchased = "보급품을 구매했습니다.";
        public string shopCloseLabel = "닫기 · Esc";
        public int[] cartonRefillPrices = { 15, 25, 35, 45 };
        [Min(0)] public int sixSlotPrice = 120;
        [Min(0)] public int eightSlotPrice = 260;

        internal int LastDay => dayThree != null ? 3 : dayTwo != null ? 2 : 1;
        internal ShiftDefinition GetDay(int day) => day switch
        {
            3 when dayThree != null => dayThree,
            2 when dayTwo != null => dayTwo,
            _ => dayOne
        };

        internal int RefillPrice(int index) => index >= 0 && index < cartonRefillPrices.Length
            ? Mathf.Max(0, cartonRefillPrices[index]) : 0;

        [Header("First person")]
        [Min(0.5f)] public float eyeHeight = 1.72f;
        [Min(0f)] public float lookSensitivity = 2.2f;
        [Min(0.1f)] public float walkSpeed = 4.45f;
        [Min(1f)] public float sprintMultiplier = 1.63f;
        [Min(0.1f)] public float jumpHeight = 0.9f;
        [Min(0.1f)] public float gravity = 18f;
        [Min(1f)] public float fallGravityMultiplier = 1.35f;
        [Min(0f)] public float airSteering = 10f;
        [Min(0f)] public float walkBob = 0.032f;
        [Min(0f)] public float sprintBob = 0.055f;
        [Min(0.1f)] public float metersPerStep = 1.7f;
        [Min(0f)] public float landingDip = 0.055f;
        [Min(0f)] public float carryMotionScale = 1f;
        [Header("Third person")]
        [Min(.6f)] public float thirdPersonDistance = 3.2f;
        [Min(0f)] public float thirdPersonShoulder = .64f;
        [Min(0f)] public float thirdPersonLift = .22f;
        [Min(.08f)] public float thirdPersonCollisionRadius = .25f;
        [Min(1f)] public float thirdPersonRecoverySpeed = 8f;

        [Header("Stamina")]
        [Min(1f)] public float staminaCapacity = 140f;
        [Min(0f)] public float sprintCost = 16f;
        [Min(0f)] public float recoveryRate = 25f;

        internal ItemDefinition FindItem(int id)
        {
            if (id <= 0)
                return null;

            return FindIn(itemPrefabs, id) ?? FindIn(cartonPrefabs, id);
        }

        private static ItemDefinition FindIn(GameObject[] prefabs, int id)
        {
            foreach (GameObject prefab in prefabs)
            {
                var definition = prefab != null ? prefab.GetComponent<WarehouseItem>()?.Definition : null;
                if (definition != null && definition.id == id)
                    return definition;
            }
            return null;
        }

        internal string Feedback(WorkshopFeedback message) => message switch
        {
            WorkshopFeedback.NoSpace => noSlotMessage,
            WorkshopFeedback.EmptyCarton => emptyCartonMessage,
            WorkshopFeedback.Protrudes => protrudesMessage,
            WorkshopFeedback.ItemUnavailable => itemUnavailable,
            WorkshopFeedback.PackingChanged => packingChanged,
            WorkshopFeedback.Overlap => overlapMessage,
            WorkshopFeedback.NestedCarton => nestedCartonMessage,
            WorkshopFeedback.PutOnFloor => placementMessage,
            WorkshopFeedback.LoadedCarton => loadedCartonMessage,
            WorkshopFeedback.Sealed => sealedLabel,
            WorkshopFeedback.Opened => openedMessage,
            WorkshopFeedback.IntakeStarted => noticeIntake,
            WorkshopFeedback.OrdersRerolled => noticeRerolled,
            WorkshopFeedback.RerollWaiting => noticeRerollWait,
            WorkshopFeedback.BeginIntakeFirst => noticeBeginIntake,
            WorkshopFeedback.ConfirmClose => noticeEndConfirm,
            WorkshopFeedback.ShopClosed => shopClosed,
            WorkshopFeedback.ShopNoMoney => shopNoMoney,
            WorkshopFeedback.ShopPurchased => shopPurchased,
            _ => string.Empty
        };

        internal bool HasWorkshop => workerPrefab != null && hudPrefab != null && shelfPrefab != null && shiftPrefab != null &&
            dayOne != null && dayOne.destinations.Length == 3 &&
            cartonPrefabs.Length > 0 && itemPrefabs.Length > 0 && itemPrefabs[0] != null;

    }
}
