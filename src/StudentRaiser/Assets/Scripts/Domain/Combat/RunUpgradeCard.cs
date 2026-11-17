namespace StudentRaiser
{
    // IDs 0-11 and saved names remain stable. New entries are append-only.
    public enum RunUpgrade
    {
        Power, Rapid, Range, ExtraPencil, Sharp, SharpPower, Highlighter, HighlighterSpread, Pickup, MoveSpeed,
        Eraser, EraserPower,
        Compass, PaperPlane, Ink, Chalk, Static, Bell, Trail, Axis, Apple, Guard,
        GlobalPower, Area, Duration, Armor, Regeneration, Growth, Revival, Curse,
        MovingStudy, Concentration, Ricochet, HealingPulse,
        EvolvedSharp, EvolvedHighlighter, EvolvedEraser, EvolvedCompass, EvolvedPlane,
        EvolvedInk, EvolvedChalk, EvolvedStatic, EvolvedBell, EvolvedTrail, EvolvedAxis, EvolvedApple, EvolvedGuard,
        Recovery
    }

    internal enum RunCardKind { Pencil, Weapon, WeaponUpgrade, Support, Study, Evolution, Recovery }

    internal readonly struct RunUpgradeCard
    {
        private static readonly RunUpgradeCard[] Catalog =
        {
            new RunUpgradeCard("굵은 심", "연필 피해 +5 · 최대 6단계", 6, weight:65),
            new RunUpgradeCard("속필", "모든 공격 재사용 시간 -5%p · 최대 -25%", 5, kind:RunCardKind.Support, weight:65),
            new RunUpgradeCard("멀리 던지기", "연필 사거리 +1 · 최대 +4", 4, weight:25),
            new RunUpgradeCard("연필 한 자루 더", "연필 대상 +1 · 다른 도구는 2단계마다 수량 +1", 3, kind:RunCardKind.Support, weight:45),
            new RunUpgradeCard("전교 1등의 샤프", "직선 관통 공격 습득 · 전투 도구 1칸", 1, kind:RunCardKind.Weapon, weight:35),
            new RunUpgradeCard("샤프심 보충", "샤프 피해 +2 · 2·4단계에 관통 폭 증가", 4, RunUpgrade.Sharp, RunCardKind.WeaponUpgrade,95),
            new RunUpgradeCard("과도한 형광펜", "표식 피해 +30% · 2회 명중 또는 처치 시 폭발", 1, kind:RunCardKind.Weapon, weight:35),
            new RunUpgradeCard("두꺼운 형광펜", "표식 대상 +1 · 폭발 피해 +2", 4, RunUpgrade.Highlighter,RunCardKind.WeaponUpgrade,95),
            new RunUpgradeCard("조각 수집 노트", "지식 조각 회수 반경 +0.45", 4, kind:RunCardKind.Support, weight:45),
            new RunUpgradeCard("가벼운 실내화", "이동 속도 +8%p · 훈련과 합산 최대 +20%", 3, kind:RunCardKind.Support, weight:60),
            new RunUpgradeCard("말끔한 지우개", "주기적인 근접 파동 · 잡몹 밀침", 1, kind:RunCardKind.Weapon, weight:35),
            new RunUpgradeCard("튼튼한 지우개", "파동 피해 +2 · 2·4단계에 파동 범위 증가", 4,RunUpgrade.Eraser,RunCardKind.WeaponUpgrade,95),
            new RunUpgradeCard("컴퍼스 궤도", "주변을 회전하는 촉 · 강화마다 피해·회전 유지 증가",5,kind:RunCardKind.Weapon,weight:40),
            new RunUpgradeCard("종이비행기", "왕복 관통 공격 · 왕복 각각 1회 적중",5,kind:RunCardKind.Weapon,weight:40),
            new RunUpgradeCard("쏟아진 잉크병", "바닥 지속 피해 · 겹친 웅덩이 피해는 중첩 안 됨",5,kind:RunCardKind.Weapon,weight:40),
            new RunUpgradeCard("튕기는 분필", "서로 다른 적 사이를 최대 3~5회 공격",5,kind:RunCardKind.Weapon,weight:35),
            new RunUpgradeCard("정전기 실험", "주변 적으로 방전 전달 · 같은 적 중복 명중 없음",5,kind:RunCardKind.Weapon,weight:30,minLevel:4),
            new RunUpgradeCard("쉬는 시간 종", "주변 잡몹 둔화 · 보스 공격 동작 유지",5,kind:RunCardKind.Weapon,weight:20,minLevel:6),
            new RunUpgradeCard("분필 낙서", "이동한 길에 지속 피해 · 제자리에서는 생성 안 됨",5,kind:RunCardKind.Weapon,weight:35),
            new RunUpgradeCard("수학 좌표축", "학생 중심 세로 관통선 · 강화 시 폭·피해 증가",5,kind:RunCardKind.Weapon,weight:35),
            new RunUpgradeCard("뉴턴의 사과", "정예·보스 우선 낙하 · 착탄 지점 고정",5,kind:RunCardKind.Weapon,weight:25,minLevel:4),
            new RunUpgradeCard("책가방 가드", "주기적으로 짧은 피해 흡수막 · 최대 30 · 최대 3초",5,kind:RunCardKind.Weapon,weight:18,minLevel:8),
            new RunUpgradeCard("진한 필기", "모든 공격 피해 +8%p · 최대 +40%",5,kind:RunCardKind.Support,weight:60),
            new RunUpgradeCard("넓은 공책", "적용 가능한 공격 반경·폭 +8%p · 최대 +32%",4,kind:RunCardKind.Support,weight:60),
            new RunUpgradeCard("코팅 책갈피", "지속 공격 유지 +10%p · 둔화는 절반 적용",4,kind:RunCardKind.Support,weight:45),
            new RunUpgradeCard("튼튼한 책표지", "받는 피해 -4%p · 최대 -16% · 피해 최소 1",4,kind:RunCardKind.Support,weight:45),
            new RunUpgradeCard("보건실 밴드", "초당 체력 0.04 회복 · 최대 0.20 · 전투 중만",5,kind:RunCardKind.Support,weight:22),
            new RunUpgradeCard("예습 노트", "획득 경험치 +6%p · 최대 +24% · 소수점 이월",4,kind:RunCardKind.Support,weight:35),
            new RunUpgradeCard("비상 수험표", "이번 시험에서 1회 부활 · 체력 30%",1,kind:RunCardKind.Support,weight:8,minLevel:10),
            new RunUpgradeCard("심화 문제집", "일반 몹 소환 간격 -4%p · 최대 -12% · 체력 동일",3,kind:RunCardKind.Support,weight:12,minLevel:12),
            new RunUpgradeCard("이동 수업", "이동 중 공격 재사용 시간 10% 단축",1,kind:RunCardKind.Study,weight:14,minLevel:8),
            new RunUpgradeCard("한 과목 집중", "빈 도구 칸마다 피해 +6% · 재사용 -3% · 최대 3칸",1,kind:RunCardKind.Study,weight:12,minLevel:8),
            new RunUpgradeCard("튕기는 답안", "연필 적중 후 다른 적 1명에게 60% 피해",1,kind:RunCardKind.Study,weight:12,minLevel:8),
            new RunUpgradeCard("보건실 반격", "실제 회복 시 초당 최대 1회 근접 파동",1,RunUpgrade.Regeneration,RunCardKind.Study,10,8),
            new RunUpgradeCard("수석의 자동샤프", "샤프 최대 + 속필 3 · 피해 +20%, 관통 폭 +25%",1,RunUpgrade.Sharp,RunCardKind.Evolution),
            new RunUpgradeCard("만점 채점", "형광펜 최대 + 공책 3 · 폭발 피해·반경 +20%",1,RunUpgrade.Highlighter,RunCardKind.Evolution),
            new RunUpgradeCard("오답 삭제", "지우개 최대 + 책표지 3 · 피해 +25%, 밀침 +20%",1,RunUpgrade.Eraser,RunCardKind.Evolution),
            new RunUpgradeCard("황금비 컴퍼스", "컴퍼스 5 + 책갈피 3 · 피해 +25%, 회전 촉 +1",1,RunUpgrade.Compass,RunCardKind.Evolution),
            new RunUpgradeCard("수석 종이편대", "비행기 5 + 추가 연필 3 · 피해 +20%, 왕복 범위 증가",1,RunUpgrade.PaperPlane,RunCardKind.Evolution),
            new RunUpgradeCard("잉크 바다", "잉크병 5 + 공책 3 · 피해·유지 +20%",1,RunUpgrade.Ink,RunCardKind.Evolution),
            new RunUpgradeCard("무한 분필", "분필 5 + 책갈피 3 · 추가 공격 2회 · 반복 명중 금지",1,RunUpgrade.Chalk,RunCardKind.Evolution),
            new RunUpgradeCard("테슬라 교실", "정전기 5 + 추가 연필 3 · 피해 +20%, 전달 +1",1,RunUpgrade.Static,RunCardKind.Evolution),
            new RunUpgradeCard("종례 방송", "쉬는 시간 종 5 + 속필 3 · 둔화 반경 +25%",1,RunUpgrade.Bell,RunCardKind.Evolution),
            new RunUpgradeCard("풀이의 발자취", "낙서 5 + 실내화 3 · 피해·유지 +20%",1,RunUpgrade.Trail,RunCardKind.Evolution),
            new RunUpgradeCard("직교 좌표계", "좌표축 5 + 공책 3 · 가로선 추가 · 중복 명중 없음",1,RunUpgrade.Axis,RunCardKind.Evolution),
            new RunUpgradeCard("만유인력", "사과 5 + 진한 필기 3 · 피해 +25%, 반경 +20%",1,RunUpgrade.Apple,RunCardKind.Evolution),
            new RunUpgradeCard("수험생의 등껍질", "가드 5 + 책표지 3 · 충전 주기 -15% · 상한 30 유지",1,RunUpgrade.Guard,RunCardKind.Evolution),
            new RunUpgradeCard("시험 중 응급 처치", "일반 강화 완료 · 체력 8 회복",int.MaxValue,kind:RunCardKind.Recovery)
        };

        public string Title { get; }
        public string Effect { get; }
        public int MaxRank { get; }
        public RunUpgrade? Requires { get; }
        public RunCardKind Kind { get; }
        public int Weight { get; }
        public int MinLevel { get; }

        private RunUpgradeCard(string title, string effect, int maxRank = 1, RunUpgrade? requires = null,
            RunCardKind kind=RunCardKind.Pencil, int weight=1, int minLevel=2)
        {
            Title = title;
            Effect = effect;
            MaxRank = maxRank;
            Requires = requires;
            Kind=kind; Weight=weight; MinLevel=minLevel;
        }

        public static int Count => Catalog.Length;
        public static RunUpgradeCard Get(RunUpgrade upgrade) => Catalog[(int)upgrade];
    }
}
