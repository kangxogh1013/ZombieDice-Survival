using UnityEngine;

namespace ZombieDice
{
    public enum EnemyKind { Zombie, Human }
    public enum EnemyBehavior { MeleeChaser, Leaper, Shooter }
    // 절차적 모델이 손에 드는 소품
    public enum HeldProp { None, Pipe, Knife, Pistol, Rifle, Bat }

    /// <summary>
    /// 적 1종의 수치. 프리팹은 하나만 쓰고 이 데이터로 종류를 구분한다.
    /// 좀비는 headshotOnly = true (머리 외 부위는 경직만 걸림).
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Enemy", fileName = "Enemy_")]
    public class EnemyData : ScriptableObject
    {
        [Header("기본")]
        [SerializeField] private string displayName = "기본 좀비";
        [SerializeField] private EnemyKind kind = EnemyKind.Zombie;
        [SerializeField] private EnemyBehavior behavior = EnemyBehavior.MeleeChaser;
        [SerializeField] private Color color = new Color(0.45f, 0.55f, 0.4f);
        [SerializeField, Range(0.5f, 2f)] private float bodyScale = 1f;
        [Tooltip("false 면 공격받기 전까지 중립 (집주인)")]
        [SerializeField] private bool startsHostile = true;
        [Tooltip("처음 플레이어를 발견할 때 플레이어에게 공포 판정을 건다 (덩치 좀비 등)")]
        [SerializeField] private bool triggersFearOnSight;

        [Header("외형 (절차적 모델)")]
        [SerializeField] private Color skinColor = new Color(0.55f, 0.62f, 0.5f);
        [SerializeField] private Color shirtColor = new Color(0.45f, 0.45f, 0.5f);
        [SerializeField] private Color pantsColor = new Color(0.25f, 0.27f, 0.35f);
        [Tooltip("몸통 굵기 배율 (덩치 좀비 1.35)")]
        [SerializeField, Range(0.7f, 1.6f)] private float girth = 1f;
        [Tooltip("구부정한 정도 0~1")]
        [SerializeField, Range(0f, 1f)] private float hunch = 0.5f;
        [SerializeField] private HeldProp heldProp = HeldProp.None;

        [Header("모델 교체 슬롯 (에셋 스토어 모델)")]
        [Tooltip("비우면 절차적 모델 사용. 넣으면 Visual 아래에 생성하고 Animator 파라미터 Speed(float), Attack(trigger), Hit(trigger), Down(bool), Dead(bool) 를 보낸다")]
        [SerializeField] private GameObject modelPrefab;
        [Tooltip("교체 모델 크기 보정")]
        [SerializeField, Range(0.1f, 3f)] private float modelScale = 1f;

        [Header("체력")]
        [SerializeField, Min(1f)] private float maxHealth = 40f;
        [Tooltip("머리 공격으로만 체력이 깎임 (좀비)")]
        [SerializeField] private bool headshotOnly = true;
        [SerializeField, Min(1f)] private float headDamageMultiplier = 1f;
        [Tooltip("머리 공격을 막는 헬멧 횟수 (경찰 좀비 1 = 머리 2대째부터 피해)")]
        [SerializeField, Range(0, 3)] private int helmetHits;
        [Tooltip("방탄복: 몸통 피격 시 경직도 없음")]
        [SerializeField] private bool armoredBody;

        [Header("넘어짐 (다리 피격)")]
        [SerializeField] private bool canBeKnockedDown = true;
        [Tooltip("넘어져 있는 시간(초)")]
        [SerializeField, Range(0.5f, 6f)] private float knockdownDuration = 3f;

        [Header("진영")]
        [Tooltip("사람: 좀비와도 싸운다")]
        [SerializeField] private bool fightsZombies = true;

        [Header("보상")]
        [Tooltip("플레이어가 처치 시 경험치 / 등급 처치 점수")]
        [SerializeField, Min(0)] private int xpReward = 10;

        [Header("이동")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.2f;
        [SerializeField, Min(0.1f)] private float chaseSpeed = 2.8f;

        [Header("감지")]
        [SerializeField, Min(1f)] private float sightRange = 14f;
        [SerializeField, Range(10f, 360f)] private float sightAngle = 120f;
        [Tooltip("소음 반경에 곱해지는 청각 배율")]
        [SerializeField, Range(0.2f, 1.5f)] private float hearingMultiplier = 1f;

        [Header("근접 공격")]
        [SerializeField, Min(0f)] private float attackDamage = 10f;
        [SerializeField, Min(0.5f)] private float attackRange = 1.6f;
        [SerializeField, Min(0.2f)] private float attackCooldown = 1.6f;
        [Tooltip("공격 전 예비동작 시간 (이때 피하면 회피 성공)")]
        [SerializeField, Range(0.1f, 1.5f)] private float attackWindup = 0.45f;
        [Tooltip("명중 시 물릴 확률 (사람은 0)")]
        [SerializeField, Range(0f, 1f)] private float biteChance = 0.25f;

        [Header("도약 (점프 좀비)")]
        [SerializeField, Min(0f)] private float leapMinDistance = 4f;
        [SerializeField, Min(0f)] private float leapMaxDistance = 10f;
        [SerializeField, Min(0.5f)] private float leapCooldown = 5f;
        [SerializeField, Range(0.2f, 2f)] private float leapDuration = 0.7f;
        [SerializeField, Range(0.5f, 6f)] private float leapHeight = 3f;

        [Header("사격 (총든 사람)")]
        [SerializeField, Min(1f)] private float shootRange = 25f;
        [Tooltip("근거리 명중률. 거리가 멀수록 감소")]
        [SerializeField, Range(0f, 1f)] private float shootAccuracy = 0.6f;
        [SerializeField, Min(1f)] private float preferredDistance = 10f;
        [SerializeField, Min(0f)] private float shotNoiseRadius = 45f;

        [Header("스폰 (WaveDirector)")]
        [Tooltip("이 위협 단계부터 스폰 (10분 = 1단계)")]
        [SerializeField, Range(0, 10)] private int minThreatLevel;
        [SerializeField, Min(0f)] private float spawnWeight = 1f;

        [Header("드랍")]
        [SerializeField] private LootTable dropTable;

        public string DisplayName => displayName;
        public EnemyKind Kind => kind;
        public bool IsHuman => kind == EnemyKind.Human;
        public EnemyBehavior Behavior => behavior;
        public Color Color => color;
        public float BodyScale => bodyScale;
        public bool StartsHostile => startsHostile;
        public bool TriggersFearOnSight => triggersFearOnSight;
        public float MaxHealth => maxHealth;
        public bool HeadshotOnly => headshotOnly;
        public float HeadDamageMultiplier => headDamageMultiplier;
        public int HelmetHits => helmetHits;
        public bool ArmoredBody => armoredBody;
        public bool CanBeKnockedDown => canBeKnockedDown;
        public float KnockdownDuration => knockdownDuration;
        public bool FightsZombies => fightsZombies;
        public int XpReward => xpReward;
        public float WalkSpeed => walkSpeed;
        public float ChaseSpeed => chaseSpeed;
        public float SightRange => sightRange;
        public float SightAngle => sightAngle;
        public float HearingMultiplier => hearingMultiplier;
        public float AttackDamage => attackDamage;
        public float AttackRange => attackRange;
        public float AttackCooldown => attackCooldown;
        public float AttackWindup => attackWindup;
        public float BiteChance => biteChance;
        public float LeapMinDistance => leapMinDistance;
        public float LeapMaxDistance => leapMaxDistance;
        public float LeapCooldown => leapCooldown;
        public float LeapDuration => leapDuration;
        public float LeapHeight => leapHeight;
        public float ShootRange => shootRange;
        public float ShootAccuracy => shootAccuracy;
        public float PreferredDistance => preferredDistance;
        public float ShotNoiseRadius => shotNoiseRadius;
        public int MinThreatLevel => minThreatLevel;
        public float SpawnWeight => spawnWeight;
        public LootTable DropTable => dropTable;
        public Color SkinColor => skinColor;
        public Color ShirtColor => shirtColor;
        public Color PantsColor => pantsColor;
        public float Girth => girth;
        public float Hunch => hunch;
        public HeldProp HeldProp => heldProp;
        public GameObject ModelPrefab => modelPrefab;
        public float ModelScale => modelScale;
    }
}
