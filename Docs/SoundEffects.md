# 효과음 목록 (Sound Effects)

게임에 필요한 효과음을 영역별로 정리한 목록입니다. ElevenLabs 효과음 생성(MCP `text_to_sound_effects`)으로 만들고, 만든 것은 상태를 ✅로 바꿉니다.

- 지금 게임에서 나는 소리: 드래곤 날갯짓·이륙, 구슬 발사·명중(2026-12-04). 설정에 볼륨 항목은 아직 없습니다.
- 파일 위치: `Assets/_Project/Resources/Audio/<영역>/` (예: `Resources/Audio/Dragon/`). 코드가 이름으로 불러오도록 Resources 아래에 둡니다.
- 재생: `Core/Sfx.cs`(AudioSource 16개를 돌려 씀), 어떤 소리를 낼지는 규칙 클래스(예: `Core/DragonSfxRules.cs`)가 정합니다.
- 파일 이름: 묶음 소리는 `sfx_<묶음>_<번호>` 예) `sfx_wing_leather_01`, 단독 소리는 `sfx_<ID>` 예) `sfx_amb_meadow`
- 생성 단위는 아래 "공용 소리 묶음"입니다. 영역별 표는 게임 이벤트 목록이고, 각 행의 "묶음" 칸이 그 이벤트가 쓰는 소리입니다.
- 종류: **1회** = 한 번 재생, **루프** = 반복 재생(앞뒤가 이어지게 다듬어야 함), **반복** = 짧은 1회 소리를 주기적으로 재생
- 우선순위: 아래 "생성 순서"의 1차~5차를 따릅니다. 1차는 드래곤 소리입니다.
- 생성 프롬프트는 영어로 적습니다(생성 품질이 더 좋음). 성장 단계 변형(새끼·청소년·성체)은 드래곤 피격·날갯짓만 따로 생성하고, 나머지는 피치·무게만 바꿉니다.
- 상태: ⬜ 미생성 / 🎧 생성함(검토 중) / ✅ 확정

## 드래곤 소리 (최우선)

플레이어가 조종하는 드래곤이 내는 소리입니다. 게임 내내 가장 많이 듣는 소리라서 **가장 먼저 만듭니다(생성 순서 1차).**

드래곤은 성장 단계마다 몸집이 크게 달라서, 존재감이 큰 소리(피격·날갯짓)는 **단계별로 따로 생성**합니다. 나머지는 한 번 만들고 단계별로 피치·무게만 바꿉니다.

| 분류 | 묶음 | 쓰는 이벤트 | 단계 변형 |
|---|---|---|---|
| 날기 | `wing_leather` | 날갯짓(일반·박자 맞춤·실패) · 정지 비행 · 무료 날갯짓 · 과적 날갯짓 | **따로 생성** |
| 이륙 | `gust` | 이륙(등급 4) · 완벽한 이륙 · SecondWind · 날개 돌풍 | 피치 |
| 발·착지 | `step_heavy` | 도움닫기 · 지상전 걷기 · 웅크리기 | 피치 |
| | `body_thud` | 착지 · 들판 착지 · 땅 스침 · 튕기기 | 피치 |
| 숨 | `sleep_breath` | 쉬는 숨 · 계속 쓰다듬기(그르릉) | 피치 |
| 아픔 | `dragon_hurt` | 피격 · 익사 피해 · 번개 피해 | **따로 생성** |
| 먹기·잡기 | `chomp` | 공중에서 먹기 · 둥지에서 먹기 · 물약 (한 소리 `sfx_chomp`, R-408) | 피치 |
| | `grab` | 먹이 낚아채기 · 너무 무거움 | 피치 |
| 스킬 | `magic_shot` | 구슬 발사(불·물·바위·씨앗) | 청소년부터라 단계 없음 |
| | `magic_impact` | 구슬 명중 | – |
| | `water_jet` | 브레스 시작·뿜는 중·맞는 곳 (뿜는 중은 속성별로 따로, 끝 소리는 뺌) | 성체 전용 |

### 단계별로 따로 만드는 소리의 프롬프트

| 묶음 | 새끼 | 청소년 | 성체 |
|---|---|---|---|
| `wing_leather` | Small leathery wing flap, light quick flutter | Medium leathery dragon wing flap, firm whoosh | Huge leathery dragon wing beat, deep heavy whoosh of air |
| `dragon_hurt` | Tiny baby dragon yelp of pain | Young dragon pained snarl | Large dragon pained roar with heavy breath |

드래곤 목소리(`dragon_voice`: 쓰다듬기·부화·성장·성체 형태 공개)는 **보류**입니다. 만들게 되면 단계별 프롬프트는 새끼 `Cute tiny baby dragon chirp, squeaky and happy` / 청소년 `Young dragon growling chirp, playful and rough` / 성체 `Majestic large dragon roar, deep and resonant`를 씁니다.

## 공용 소리 묶음

드래곤 소리를 포함해, 비슷한 소리는 **한 번 생성해서 여러 효과음이 같이 씁니다.** 묶음마다 기본 소리를 2~3개 테이크로 만들고(`sfx_<묶음>_01~03`), 게임에서는 테이크를 무작위로 고르고 피치·볼륨을 조금씩 바꿔 재생합니다. 효과음마다 다른 점은 "구분 방법" 칸처럼 피치·길이·볼륨으로 조절하거나 다른 묶음의 소리를 한 겹 더 얹어서(레이어) 만듭니다.

이렇게 하면 따로 만들어야 할 소리가 약 200개에서 **묶음 44개 + 단독 소리 약 50개**로 줄어듭니다. 아래 영역별 표의 "묶음" 칸이 각 효과음이 쓰는 묶음이고, "단독"은 따로 만드는 소리입니다.

### 날개·바람

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| wing_leather | Single powerful leathery dragon wing flap, deep whoosh of air | flight_flap · flight_flap_perfect · flight_flap_fail · flight_hover_beat · trick_free_flap · hunt_overload | 성장 단계는 피치(새끼 높게·성체 낮게). perfect는 chime_bright 레이어, fail은 낮고 약하게, hover는 짧게 잘라 높게, overload는 느리고 무겁게 |
| wing_feather | Large feathered wings beating, loopable | griffin_wings · critter_flap | 그리핀은 낮고 크게, 하늘 생물은 높고 가볍게. 추격 중엔 재생 속도 올림 |
| wing_buzz | Insect wings buzzing loudly, loopable | beast_wasp · beast_dragonfly | 말벌은 높고 거칠게, 잠자리는 낮고 부드럽게 |
| wing_bat | Leathery bat wings fluttering with squeaks | beast_firebat · beast_cavebat | 불박쥐는 fire_crackle 레이어 |
| whoosh_pass | Fast close whoosh passing by | flight_near_miss · griffin_miss · flight_fall_out · flight_cobra · trick_roll_boost · pet_swoop · skill_orb_fly · ring_pass · hunt_pounce | 길이·피치. ring_pass는 chime_bright 레이어, pounce는 낮고 어둡게, fall_out은 볼륨이 줄어들게 |
| gust | Strong wing gust, a big push of air kicking up dust | flight_takeoff · hunt_gust · trick_perfect_launch · trick_second_wind · storm_jolt · ui_fly | 이륙 등급은 크기(Stumble 작게~Perfect 크게). perfect_launch·second_wind는 chime_bright 레이어 |
| wind_loop | Steady wind rushing past at high speed, smooth, loopable | flight_wind · ring_boost · storm_wind | 비행은 속도로 볼륨·피치 조절, 링 가속은 높게, 폭풍은 저역을 키워 거칠게 |
| air_boom | Deep air pop boom with a short rumble tail | flight_speed_pop · flight_sonic_boom · trick_dive_fear · skill_charge_release · fx_fear_pulse | speed_pop은 짧고 높게, 음속은 가장 크게, 공포 파동은 작고 낮게 반복 |

### 몸·충돌

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| step_heavy | Heavy clawed footstep on grass and dirt | flight_runup_step · flight_walk · flight_crouch · tribe_trample | 성장 단계는 피치. crouch는 발톱 긁힘만 짧게, trample은 crash_break 레이어 |
| body_thud | Heavy body landing on the ground, deep thud | flight_land · flight_ground_graze · flight_field_land · trick_bounce · named_fall · tribe_knockdown · named_deliver | land는 부드럽게, graze는 짧고 거칠게, field_land는 gust 레이어, bounce는 피치 올림, knockdown은 작게, deliver는 chime_bright 레이어 |
| crash_break | Violent crash into rock and wood, cracking and splintering | flight_crash · war_breach · tower_hit · tower_collapse | breach는 나무 위주, collapse는 길게 이어 붙임 |
| dragon_hurt | Young dragon pained grunt with impact thump | flight_hurt · water_drown_tick · storm_lightning | 성장 단계는 피치, 피해량은 볼륨. 익사는 bubbles 레이어, 번개는 전기 지직 레이어 |
| dragon_voice | Dragon chirp and growl, expressive | care_pet_tap · care_hatch · care_grow · care_adult_reveal | 단계별 3종(새끼 끽·청소년 그르릉·성체 포효)을 테이크로 만듦. 부화는 알 깨지는 소리 레이어 |
| sleep_breath | Calm slow breathing with a soft purring rumble, loopable | care_breath_idle · care_pet_hold · status_sleep | 배고프면 느리게, 쓰다듬을 땐 그르릉을 키움 |

### 물·용암

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| splash | Large creature plunging into water, big splash | water_splash_in · water_splash_out · fish_jump | 속도로 크기. 나올 때는 물줄기 흐르는 꼬리, 물고기는 작고 높게 |
| water_small | Small water plop and drip | fish_ripple · water_drip · status_slow | 간격과 볼륨 |
| bubbles | Stream of bubbles rising underwater | water_bubbles · water_sink | 가라앉을 땐 낮고 길게 |
| water_jet | High pressure water jet spraying, loopable | breath_water_start · breath_water_loop · breath_water_stop · breath_water_hit · water_wake | 시작·끝은 루프 앞뒤를 잘라 씀, 맞는 곳은 splash 레이어, 수면 스치기는 작게 |
| lava | Thick lava bubbling and sizzling, spitting sparks | lava_splash · lava_burn · amb_lava_pool · status_cook | 출입은 크게 한 번, 화상은 짧은 지글거림, 웅덩이는 루프, 익음은 작게 |

### 무기·투사체

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| ranged_fire | Bow drawn and arrow released, twang and whistle | hunter_draw · hunter_shoot · soldier_shoot · tower_fire | 테이크 3종을 활·무거운 창·빛 수정으로 만듦(인간·오크·엘프). 방어탑은 낮고 크게 |
| arrow_hit | Arrow thudding into a hard surface | arrow_hit_dragon · arrow_stick | 드래곤은 비늘에 맞는 딱딱한 소리, 땅·나무는 둔하게 |
| magic_shot | Magical projectile launched with a whooshing burst | skill_orb_fire · named_volley | 원소 4종(불·물·바위·씨앗)을 테이크로 만듦. 네임드는 낮게 |
| magic_impact | Magical projectile bursting on impact | skill_orb_impact · named_shot_hit · enemy_defeat | 원소 4종 테이크. 적 쓰러뜨림은 chime_bright 레이어 |
| goo | Creature spitting a wet goo glob that splatters | beast_glob_fire · beast_glob_hit | 발사는 앞부분, 터짐은 뒷부분 |
| puff | Soft magical poof of smoke | skill_orb_fizzle · farm_animal_out · farm_combine_fail · pet_release | 조합 실패는 크고 우스꽝스럽게, 펫은 날갯짓 레이어 |

### 물기·잡기·먹기

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| bite | Jaws snapping shut with a crunch | griffin_bite · named_bite · pet_peck | 그리핀은 부리 딱, 네임드는 가장 무겁게, 펫은 작고 높게 |
| grab | Talons snatching prey, quick grab with a thud | hunt_snatch · named_snatch · hunt_snatch_refused | 콤보마다 피치를 조금씩 올림. 거절은 미끄러지는 소리와 힘쓰는 신음 |
| struggle | Animal struggling and squirming in a grip | hunt_struggle · named_struggle · hunt_prey_kick · named_escape | 네임드는 크게 + 울음 레이어, 탈출은 마지막에 세게 |
| chomp | Chomping and gulping food | hunt_eat_air · care_eat · pet_feed · farm_feed · care_potion | 드래곤은 단계별 피치, 펫·가축은 작게, 물약은 꿀꺽 + chime_bright |

### 알림·보상·UI

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| chime_bright | Bright magical chime sparkle, short and rewarding | flight_xp_big · skill_unlock · upgrade_buy · farm_combine_success · garden_harvest_rare · pet_reveal · ring_trail_start · ring_trail_next · quest_talk · offering · trick_free_flap_ready · tribe_flag_flash · hunt_golden | 피치와 길이. 호감도 오름은 상승, 내림은 tone_negative. 황금 먹이는 작게 루프 |
| fanfare | Short triumphant fantasy fanfare | ring_trail_finish · quest_complete · nest_discover · farm_discover · alliance_accept · alliance_banner · war_capture | 둥지 발견은 가장 크게 + magic_hum, 퀘스트는 crowd_cheer 레이어. 기지 잃음은 tone_negative |
| tone_negative | Short descending muted tone | ring_trail_fail · upgrade_denied · skill_empty | 길이와 볼륨 |
| magic_hum | Magical energy humming and swelling, loopable | skill_charge · nest_barrier_unveil · farm_combine_start · farm_combine_boost | 충전은 피치가 올라감, 장막은 gust·wind_loop와 섞어 길게 |
| warn_pulse | Tense short warning pulse | named_homing_warn · hud_low_breath | 유도탄은 높고 날카롭게(가까울수록 빠르게), 숨 부족은 낮은 심장 박동처럼 |
| horn | War horn blast in the distance | quest_start · war_horn · alliance_envoy | 종족별 3종 테이크. 사절은 부드럽게 |
| ui_click | Soft wooden UI click | ui_click · upgrade_select · ui_tab | 탭은 종이 넘기는 소리 쪽으로 |
| ui_swoosh | Soft paper swoosh | ui_open · ui_close · ui_pause · upgrade_open | 닫기는 역재생, 일시정지는 먹먹하게 |

### 사람·동물·기타

| 묶음 | 기본 소리 프롬프트 | 쓰는 효과음 | 구분 방법 |
|---|---|---|---|
| crowd_cheer | Villagers cheering happily | tribe_greet | 종족별 3종 테이크. quest_complete·alliance_accept에도 레이어로 씀 |
| crowd_panic | People shouting in panic and running away | tribe_flee · hunter_flee | 사냥꾼은 인원 적게 |
| shout | Angry man shouting / disappointed murmur | tribe_herd_angry · alliance_decline | 화남·실망 2종 테이크 |
| animal_herd | Herd of animals snorting and fleeing, hooves | hunt_scatter · hunt_alert | 경계는 콧김 한 번만 잘라 씀 |
| fire_crackle | Crackling fire, loopable | amb_brazier · quest_beacon · status_burn | 봉화는 연기 바람 레이어, 화상은 작게 |
| dizzy | Cartoonish dizzy twinkling, a dazed groan | status_stun · named_stun · critter_stun | 크기로 피치 조절. 하늘 생물은 추락 whoosh_pass 레이어 |
| soil | Digging into soft soil, leafy rustle | garden_harvest · garden_plant | 수확은 뽑는 소리, 심기는 누르는 소리 |

### 단독으로 만드는 소리

묶을 곳이 없어 하나씩 만드는 소리입니다.

- 울음: griffin_screech · named_cry_* 6종(named_engage가 사용) · beast_toad · beast_serpent · beast_salamander · beast_owl · beast_golem · beast_spider · 먹이 동물 20종
- 환경음: water_underwater · amb_meadow · amb_mist_forest · amb_mirror_lake · amb_ember_peak · amb_moon_highland · amb_cave · amb_river · amb_birds · amb_flag
- 그 외: flight_skid · farm_animal_in · farm_pen_expand · care_armor · soldier_melee · status_bind · ui_result · ui_gauge_fill · hud_hp_hit(flight_hurt와 같이 재생, 만들지 않음)

## 생성 순서

기준은 **얼마나 자주 들리는가**와 **소리가 없을 때 얼마나 어색한가**입니다. 묶음 단위로 만들고, 한 차수를 다 만들어 게임에 넣어 들어 본 뒤 다음 차수로 넘어갑니다. 묶음은 그 안에서 가장 먼저 필요한 효과음의 차수를 따릅니다.

| 차수 | 무엇 | 묶음 | 단독 |
|---|---|---|---|
| **1차** | **드래곤 소리 전부** (위 "드래곤 소리" 표) | wing_leather · gust · step_heavy · body_thud · sleep_breath · dragon_hurt · chomp · grab · magic_shot · magic_impact · water_jet | – |
| **2차** | 나머지 매 비행마다 들리는 소리 | wind_loop · crash_break · struggle · splash · ui_click · ui_swoosh | ui_result |
| **3차** | 자주 만나는 적과 보상·알림 | puff · tone_negative · magic_hum · air_boom · ranged_fire · arrow_hit · crowd_panic · wing_feather · bite · whoosh_pass · animal_herd · bubbles · chime_bright | griffin_screech · flight_skid · water_underwater · amb_meadow |
| **4차** | 특정 장소·시스템에서만 들리는 소리 | fanfare · lava · goo · wing_buzz · wing_bat · dizzy · warn_pulse · soil · water_small · fire_crackle | 네임드 울음 6종 · 둥지 몬스터 울음 6종 · 지형 환경음 7종 · farm_animal_in · farm_pen_expand · care_armor · ui_gauge_fill |
| **5차** | 늦게 열리는 종족 전쟁과 세부 | horn · crowd_cheer · shout | soldier_melee · status_bind · amb_birds · amb_flag · 먹이 동물 울음 20종 |
| ⏸ 보류 | 사용자가 일단 뺌 | dragon_voice | – |

1차 안에서는 날갯짓 → 피격 → 이륙·착지·발소리 → 먹기·잡기·숨 → 스킬 순으로 만듭니다. 드래곤 소리는 단계별 변형까지 1차에서 모두 만들고, 다른 묶음의 변형(원소·종족)은 기본형 하나를 먼저 만든 뒤 나머지 테이크를 다음 차수에 채워도 됩니다.

## 변형 기준

| 구분 | 값 |
|---|---|
| 성장 단계 | 새끼(Hatchling) · 청소년(Juvenile) · 성체(Adult) |
| 원소 | 땅 · 물 · 불 · 바람 · 빛 · 어둠 |
| 성체 형태 | Hunter(땅) · Tide(물) · Ember(불) · Grove(바람) · Radiant(빛) · Umbra(어둠) · Prism |
| 둥지 지형 | 초원(집) · 안개숲 · 거울호수 · 불꽃봉우리 · 달고원 · 바위동굴 |
| 종족 | 인간 · 오크 · 엘프 |

## 1. 비행

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| 🎧 | flight_flap | `wing_leather` | 날갯짓 | 1회 | 단계 3 | `DragonFlightController.Flapped` | Single powerful leathery dragon wing flap, deep whoosh of air |
| 🎧 | flight_flap_perfect | `wing_leather` | 박자 맞춘 날갯짓 | 1회 | – | `FlapOutcome.Perfect` | Crisp strong wing flap with a bright airy accent, satisfying |
| 🎧 | flight_flap_fail | `wing_leather` | 기력 없는 날갯짓 | 1회 | – | `FlapOutcome.Failed` | Weak tired wing flutter, limp and breathy |
| 🎧 | flight_hover_beat | `wing_leather` | 정지 비행 날갯짓 | 반복 | – | `HoverBeat` | Short quick wing beat, light buzzing flutter |
| ✅ | flight_runup_step | `step_heavy` | 도움닫기 발소리 | 반복 | 단계 3 | `StepRunUp` | Heavy clawed footstep running on grass and dirt |
| ✅ | flight_crouch | `step_heavy` | 이륙 전 웅크리기 | 1회 | – | `FlightSession.UpdateRunUp` | Creature crouching, claws digging into dirt, tension |
| 🎧 | flight_takeoff | `gust` | 이륙 | 1회 | 등급 4(Stumble·Weak·Good·Perfect) | `Launched` | Dragon leaping into the air with a big wing push and gust |
| 🎧 | flight_wind | `wind_loop` | 비행 바람 | 루프 | 속도로 볼륨·피치 조절 | `SpeedJuice` | Steady wind rushing past at high speed, smooth, loopable |
| ⬜ | flight_speed_pop | `air_boom` | 속도 단계 돌파(44 m/s) | 1회 | – | `SpeedJuice.UpdateTiers` | Sharp air pop with a rising whoosh |
| ⬜ | flight_sonic_boom | `air_boom` | 음속 돌파(61 m/s) | 1회 | – | `SpeedJuice.UpdateTiers` | Deep sonic boom crack with rolling thunder tail |
| ⬜ | flight_cobra | `whoosh_pass` | 코브라 기동 | 1회 | – | `CobraStarted` | Wings flaring hard against the air, abrupt braking whoosh |
| ✅ | flight_ground_graze | `body_thud` | 땅 스침 충돌 | 1회 | – | `TouchedGround` | Heavy body scraping hard against dirt, thud and crunch |
| ⬜ | flight_skid | 단독 | 미끄러짐 | 루프 | – | `Model.Skid` | Large body sliding across grass and dirt, continuous scrape |
| ⬜ | flight_land | `body_thud` | 안전 착지 | 1회 | 단계 3 | `EndFlight(Landed)` | Dragon landing softly on ground, claws touching down, wings folding |
| ⬜ | flight_field_land | `body_thud` | 들판 착지 | 1회 | – | `FieldLanded` | Heavy landing with a burst of dust |
| ✅ | flight_crash | `crash_break` | 벽·나무 충돌 | 1회 | – | 충돌 처리 | Violent crash into rock and wood, cracking branches, heavy impact |
| ⬜ | flight_fall_out | `whoosh_pass` | 맵 밖 추락 | 1회 | – | 범위 이탈 | Falling whoosh fading away into distance |
| ✅ | flight_hurt | `dragon_hurt` | 드래곤 피격 | 1회 | 피해량 대·소 | `Damaged` | Young dragon pained grunt with impact thump |
| ⬜ | flight_near_miss | `whoosh_pass` | 지형 근접 비행 | 1회 | – | `UpdateNearMiss` | Fast close whoosh passing by rock |
| ⬜ | flight_xp_big | `chime_bright` | 큰 경험치 획득 | 1회 | – | `FlightSession.AddXp` | Bright magical chime sparkle, rewarding |
| ⬜ | flight_walk | `step_heavy` | 지상전 걷기 | 반복 | – | `DragonFlightController.Walk` | Heavy dragon footstep on packed earth |

### 물·용암

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| ⬜ | water_splash_in | `splash` | 입수 | 1회 | 속도 대·소 | `Splashed` | Large creature diving into a lake, big splash |
| ⬜ | water_splash_out | `splash` | 물 밖으로 | 1회 | – | `Splashed` | Creature bursting out of water, splash and streaming droplets |
| ⬜ | water_underwater | 단독 | 수중 분위기 | 루프 | – | `UnderwaterView` | Muffled underwater ambience, low rumble, soft bubbles, loopable |
| ⬜ | water_bubbles | `bubbles` | 수중 거품 | 루프 | – | `WaterSplashFx.Bubbles` | Stream of small bubbles rising underwater |
| ⬜ | water_drip | `water_small` | 물 떨어짐 | 루프(짧게) | – | 물 밖 직후 | Water dripping off a large body onto a surface |
| ⬜ | water_wake | `water_jet` | 수면 스치기 | 루프 | – | `WaterWakeFx` | Fast skimming over water surface, spray hiss |
| ✅ | water_drown_tick | `dragon_hurt` | 숨 부족 피해 | 반복 | – | 숨 게이지 0 | Choking gurgle underwater with bubble burst |
| ⬜ | water_sink | `bubbles` | 지쳐 가라앉기 | 1회 | – | `SinkStarted` | Heavy body sinking into deep water, slow gurgle |
| ⬜ | lava_splash | `lava` | 용암 출입 | 1회 | – | `LavaSplashed` | Thick lava splash with sizzling and spitting sparks |
| ⬜ | lava_burn | `lava` | 용암 화상 | 반복 | – | 용암 안 | Sizzling burn hiss |

### 업그레이드 기술

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ✅ | trick_second_wind | `gust` | SecondWind | 1회 | `FlightTrickDriver` | Rush of fresh wind with rising magical shimmer |
| ✅ | trick_bounce | `body_thud` | Bounce | 1회 | `FlightTrickDriver` | Springy bounce off ground, elastic thump |
| ⬜ | trick_roll_boost | `whoosh_pass` | 배럴 롤 가속 | 1회 | `FlightTrickDriver` | Spinning whoosh with a speed burst |
| ⬜ | trick_free_flap_ready | `chime_bright` | 무료 날갯짓 준비 | 1회 | `FlightTrickDriver` | Soft ready chime, light and airy |
| ⬜ | trick_free_flap | `wing_leather` | 무료 날갯짓 | 1회 | `FlightTrickDriver` | Wing flap with a magical glimmer |
| ✅ | trick_perfect_launch | `gust` | 완벽한 이륙 | 1회 | `FlightTrickDriver` | Explosive takeoff gust with triumphant shimmer |
| ⬜ | trick_dive_fear | `air_boom` | 급강하 공포(Dragon Fear) | 1회 | `StepDiveFear` | Deep shockwave boom on ground impact, intimidating |
| ⬜ | ring_pass | `whoosh_pass` | 속도 링 통과 | 1회 | `SpeedRings.Passed` | Whoosh through a magical ring with bright chime |
| ⬜ | ring_boost | `wind_loop` | 링 가속 바람 | 루프 | `SpeedRings` | Strong tailwind boost rush, loopable |

## 2. 스킬·브레스

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| 🎧 | skill_orb_fire | `magic_shot` | 구슬 발사 | 1회 | 불·물·바위·씨앗 | `DragonSkills.FireOrb` | (불) Fireball launched with a whooshing burst of flame |
| ⬜ | skill_orb_fly | `whoosh_pass` | 구슬 비행 | 루프 | 원소 4 | 투사체 | Small magical projectile whooshing through the air, loopable |
| 🎧 | skill_orb_impact | `magic_impact` | 구슬 명중 | 1회 | 불·물·바위·씨앗 | `BoltBlast.Impact` | (바위) Rock projectile smashing and shattering on impact |
| ⬜ | skill_orb_fizzle | `puff` | 구슬 소멸 | 1회 | – | 수명 끝 | Small magic fizzling out, soft puff |
| 🎧 | skill_charge | `magic_hum` | 충전 시작·충전 | 1회 + 루프 | – | 메가 블래스트 | Magical energy charging up, rising hum, loopable sustain |
| ⬜ | skill_charge_release | `air_boom` | 충전 발사 | 1회 | 충전량 대·소 | `ReleaseShakeNow` | Massive magical blast release, deep boom |
| ⬜ | skill_unlock | `chime_bright` | 새 스킬 열림 | 1회 | – | `SkillHUD.UpdateSparkles` | Sparkling magical unlock chime |
| ⬜ | skill_empty | `tone_negative` | 충전 횟수 없음 | 1회 | – | `SkillHUD` | Dull empty click, muted |
| 🎧 | breath_water_start | `water_jet` | 물 브레스 시작 | 1회 | – | `DragonSkills` | High pressure water jet bursting out |
| 🎧 | breath_water_loop | `water_jet` | 물 브레스 유지 | 루프 | – | `Breathe` | Continuous powerful water jet spray, loopable |
| ⏸ | breath_water_stop | `water_jet` | 물 브레스 끝 | 1회 | – | `StopBreath` | (사용자가 일단 뺌, 2026-12-05) |
| 🎧 | breath_water_hit | `water_jet` | 물줄기 맞는 곳 | 루프 | – | `WaterBreathFx` | Water jet splashing hard against a surface |
| ⬜ | fx_fear_pulse | `air_boom` | 공포 오라 파동 | 반복 | – | `DragonFearPulse` | Low ominous pulse, deep throb |

기획만 되어 있고 아직 코드에 연결되지 않은 브레스(불·꽃가루·포효·무지개)는 연결할 때 추가합니다.

### 상태 이상 (대상에 붙는 효과)

| 상태 | ID | 묶음 | 효과 | 종류 | 프롬프트 |
|---|---|---|---|---|---|
| ⬜ | status_stun | `dizzy` | 기절(별) | 루프 | Cartoonish dizzy twinkling stars circling |
| ⬜ | status_bind | 단독 | 덩굴 속박 | 1회 | Vines creaking and tightening around a body |
| ⬜ | status_sleep | `sleep_breath` | 잠 | 루프 | Soft sleepy breathing, gentle |
| ⬜ | status_burn | `fire_crackle` | 화상 | 루프 | Small embers crackling |
| ⬜ | status_slow | `water_small` | 감속(물방울) | 루프 | Slow heavy water drips |
| ⬜ | status_cook | `lava` | 익음 | 1회 | Meat sizzling briefly on fire |

## 3. 사냥·먹이

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| ✅ | hunt_snatch | `grab` | 먹이 낚아채기 | 1회 | 콤보 단계로 피치 상승 | `FlightSession.Caught` | Talons snatching prey, quick grab with a thud |
| ✅ | hunt_snatch_refused | `grab` | 너무 무거움 | 1회 | – | `FlightSession` | Strained grunt, claws slipping off a heavy body |
| ⬜ | hunt_gust | `gust` | 날개 돌풍 | 1회 | – | `SnatchZone.Gusted` | Strong wing gust kicking up dust |
| ⬜ | hunt_prey_kick | `struggle` | 먹이가 걷어참 | 1회 | – | 잡을 때 저항 | Animal kicking back, hoof thump |
| ⬜ | hunt_struggle | `struggle` | 들고 가는 먹이 몸부림 | 반복 | – | `UpdateStruggle` | Animal struggling and squirming in grip |
| ⬜ | hunt_overload | `wing_leather` | 과적 흔들림 | 반복 | – | 과적 | Dragon straining under heavy weight, labored wingbeat |
| ✅ | hunt_eat_air | `chomp` | 공중에서 먹기 | 1회 | – | `EatInAir` | Dragon chomping and gulping food |
| ⬜ | hunt_golden | `chime_bright` | 황금 먹이 반짝임 | 루프 | – | `Prey` | Gentle magical sparkle shimmer, loopable |
| ⬜ | hunt_alert | `animal_herd` | 먹이 경계(?/!) | 1회 | ?·! | `AwarenessMarks` | Animal startled snort |
| ⬜ | hunt_scatter | `animal_herd` | 무리 흩어짐 | 1회 | – | `ScatterHerd` | Herd of animals fleeing, hooves stampeding |
| ⬜ | hunt_pounce | `whoosh_pass` | 그림자 덮치기 정지 | 1회 | – | `ShadowPounce` | Dark ominous whoosh freezing in place |
| ⬜ | fish_ripple | `water_small` | 물고기 물결 | 반복 | – | `FishRipple` | Tiny water ripple plop |
| ⬜ | fish_jump | `splash` | 물고기 점프 | 1회 | – | `Prey.Splash` | Small fish leaping out of water and splashing back |

동물 울음은 종류가 많아서 4차로 둡니다: 들소·멧돼지·소·슬라임·땅거북·연어·바위게·리자드맨·불도마뱀·불염소·잿빛여우·토끼·양·사슴·달사슴·빛토끼·해사슴·고블린·늑대·그늘멧돼지.

## 4. 적

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| ⬜ | enemy_defeat | `magic_impact` | 적 쓰러뜨림 | 1회 | – | `SkillTargets.Defeated` | Enemy defeated, impact thud with a reward chime |
| ⬜ | hunter_draw | `ranged_fire` | 사냥꾼 활 당김 | 루프(짧게) | – | `HostileSpawner` | Bowstring creaking as it is drawn |
| ⬜ | hunter_shoot | `ranged_fire` | 화살 발사 | 1회 | – | `HostileSpawner.Fire` | Arrow released, twang and whistle |
| ⬜ | arrow_hit_dragon | `arrow_hit` | 화살이 드래곤에 맞음 | 1회 | – | `HostileSpawner` | Arrow striking hard scales, sharp thunk |
| ⬜ | arrow_stick | `arrow_hit` | 화살이 땅·나무에 박힘 | 1회 | – | `HostileSpawner` | Arrow thudding into wood |
| ⬜ | hunter_flee | `crowd_panic` | 사냥꾼 겁먹고 도망 | 1회 | – | `HostileSpawner` | Men shouting in panic and running |
| ⬜ | griffin_wings | `wing_feather` | 그리핀 날갯짓 | 루프 | 추격 시 빨라짐 | `HostileSpawner` | Large feathered wings beating, loopable |
| ⬜ | griffin_screech | 단독 | 그리핀 경계 | 1회 | – | `AwarenessMarks` | Eagle-like griffin screech |
| ⬜ | griffin_bite | `bite` | 그리핀 물기 | 1회 | – | `HostileSpawner` | Beak snapping bite with impact |
| ⬜ | griffin_miss | `whoosh_pass` | 그리핀 헛돌진 | 1회 | – | `HostileSpawner` | Fast swoosh passing by |
| ⬜ | beast_glob_fire | `goo` | 몬스터 침 발사 | 1회 | 지형별 | `HostileSpawner.Beasts` | Creature spitting a gooey glob |
| ⬜ | beast_glob_hit | `goo` | 침 터짐 | 1회 | 지형별 | `Burst` | Wet goo splatter |

### 둥지 몬스터 (지형별)

| 상태 | ID | 묶음 | 지형 | 몬스터 | 프롬프트 |
|---|---|---|---|---|---|
| ⬜ | beast_wasp | `wing_buzz` | 안개숲 | 독말벌 떼 | Swarm of large wasps buzzing, loopable |
| ⬜ | beast_toad | 단독 | 안개숲 | 독두꺼비 | Large toad croaking with throat sac puff |
| ⬜ | beast_dragonfly | `wing_buzz` | 거울호수 | 잠자리 떼 | Dragonfly wings whirring, loopable |
| ⬜ | beast_serpent | 단독 | 거울호수 | 물뱀 | Water serpent hiss with splash |
| ⬜ | beast_firebat | `wing_bat` | 불꽃봉우리 | 불박쥐 | Bat wings flapping with crackling embers |
| ⬜ | beast_salamander | 단독 | 불꽃봉우리 | 용암 도롱뇽 | Lizard hiss with bubbling lava |
| ⬜ | beast_owl | 단독 | 달고원 | 올빼미 | Owl hoot and soft wing flaps |
| ⬜ | beast_golem | 단독 | 달고원 | 수정 골렘 | Crystal golem grinding and chiming |
| ⬜ | beast_cavebat | `wing_bat` | 바위동굴 | 동굴박쥐 | Cave bats squeaking and fluttering |
| ⬜ | beast_spider | 단독 | 바위동굴 | 거미 | Giant spider legs skittering, hiss |

### 네임드 몬스터

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ⬜ | named_engage | 단독 | 전투 시작(포효) | 1회 | `NamedMonsters.Engage` | 종마다 아래 울음 사용 |
| ⬜ | named_bite | `bite` | 물기 | 1회 | `NamedMonsters` | Massive jaws biting with crushing impact |
| ⬜ | named_volley | `magic_shot` | 탄 발사 | 1회 | `Volley` | Magical projectile launched with a hum |
| ⬜ | named_shot_hit | `magic_impact` | 탄이 드래곤에 맞음 | 1회 | `NamedMonsters` | Magic projectile hitting with a burst |
| ⬜ | named_homing_warn | `warn_pulse` | 유도탄 경고음 | 반복 | 가까울수록 빨라짐 | Short tense warning beep, magical |
| ⬜ | named_stun | `dizzy` | 기절 | 1회 | `Stun` | Heavy creature dazed, dizzy groan |
| ⬜ | named_fall | `body_thud` | 추락·쿵 | 1회 | `Fall` | Large creature falling and slamming into the ground |
| ⬜ | named_snatch | `grab` | 낚아채기 | 1회 | `NamedMonsters` | Talons grabbing a heavy creature |
| ⬜ | named_struggle | `struggle` | 몸부림 | 반복 | `NamedMonsters` | Large beast thrashing and roaring in a grip |
| ⬜ | named_escape | `struggle` | 빠져나감 | 1회 | `Escape` | Creature breaking free with an angry roar |
| ⬜ | named_deliver | `body_thud` | 둥지에 전달 | 1회 | `TryDeliver` | Heavy thud on stone with triumphant chime |
| ⬜ | named_cry_cockatrice | 단독 | 돌깃 코카트리스 울음 | 1회 | 집 | Rooster-like reptile shriek, stony |
| ⬜ | named_cry_peryton | 단독 | 이끼뿔 페리톤 울음 | 1회 | 안개숲 | Stag bellow mixed with bird cry |
| ⬜ | named_cry_amphiptere | 단독 | 물날개 뱀 울음 | 1회 | 거울호수 | Winged serpent hiss with watery gurgle |
| ⬜ | named_cry_chimera | 단독 | 불꽃 키메라 울음 | 1회 | 불꽃봉우리 | Lion roar layered with goat bleat and fire |
| ⬜ | named_cry_manticore | 단독 | 달그림자 만티코어 울음 | 1회 | 달고원 | Deep lion growl with eerie echo |
| ⬜ | named_cry_gargoyle | 단독 | 바위껍질 가고일 울음 | 1회 | 바위동굴 | Stone grinding growl, gravelly |

### 하늘 생물·펫

| 상태 | ID | 묶음 | 이벤트 | 종류 | 프롬프트 |
|---|---|---|---|---|---|
| ⬜ | critter_flap | `wing_feather` | 하늘 생물 날갯짓 | 루프 | Gentle flapping of a flying creature, loopable |
| ⬜ | critter_stun | `dizzy` | 하늘 생물 기절·추락 | 1회 | Small creature dazed squeak and falling whoosh |
| ⬜ | pet_peck | `bite` | 펫 쪼기 공격 | 1회 | Small beak peck, quick |
| ⬜ | pet_swoop | `whoosh_pass` | 펫 급강하 사냥 | 1회 | Quick diving swoop and grab |

## 5. 둥지·돌보기

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| ⬜ | care_pet_tap | `dragon_voice` | 쓰다듬기(톡) | 1회 | 단계 3 | `NestDragonTouch` | Cute happy baby dragon chirp |
| ✅ | care_pet_hold | `sleep_breath` | 계속 쓰다듬기 | 루프 | 단계 3 | `NestDragonTouch` | Content dragon purring rumble, loopable |
| ✅ | care_breath_idle | `sleep_breath` | 쉬는 숨소리 | 루프 | 배고픔이면 느리게 | `NestDragonView` | Calm slow breathing of a resting creature |
| ✅ | care_eat | `chomp` | 먹이 먹기 | 1회 | 단계 3 | `DragonCare.Fed` | Dragon happily chomping and swallowing meat |
| ⬜ | care_grow | `dragon_voice` | 성장 단계 상승 | 1회 | – | `StageChanged` | Magical growth swell, rising shimmer and roar |
| ⬜ | care_adult_reveal | `dragon_voice` | 성체 형태 드러남 | 1회 | 형태 7 | `DragonLook.Refresh` | Majestic adult dragon roar with magical burst |
| ⬜ | care_hatch | `dragon_voice` | 알 부화 | 1회 | – | `HatchNewEgg` | Eggshell cracking open and a tiny dragon squeak |
| ⬜ | care_potion | `chomp` | 물약 마시기 | 1회 | – | `UsePotion` | Gulping a potion with a soft healing chime |
| ⬜ | care_armor | 단독 | 갑옷 착용·해제 | 1회 | – | `UpdateArmor` | Metal armor plates clanking into place |
| ⬜ | pet_feed | `chomp` | 펫 먹이 주기 | 1회 | – | `FeedPet` | Small creature nibbling happily |
| ⬜ | pet_reveal | `chime_bright` | 펫 공개 | 1회 | – | `RevealPet` | Surprise reveal sparkle |
| ⬜ | pet_release | `puff` | 펫 놓아주기 | 1회 | – | `PetPicker` | Gentle flutter away, soft farewell chime |

## 6. 농장·정원

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ⬜ | farm_animal_in | 단독 | 동물 들어옴 | 1회 | `FarmPenView` | Cheerful pop as an animal appears |
| ⬜ | farm_animal_out | `puff` | 동물 사라짐 | 1회 | `FarmPenView` | Soft shrinking poof |
| ⬜ | farm_pen_expand | 단독 | 우리 확장 | 1회 | `FarmPenView` | Wooden fence posts hammered into place |
| ⬜ | farm_feed | `chomp` | 동물 먹이 | 1회 | `FarmPanel` | Animal munching feed |
| ⬜ | farm_combine_start | `magic_hum` | 조합 시작 | 1회 | `FarmPanel` | Magical bubbling cauldron start |
| ⬜ | farm_combine_boost | `magic_hum` | 조합 가속 | 1회 | `FarmPanel` | Quick magical speed-up whirl |
| ⬜ | farm_combine_success | `chime_bright` | 조합 성공 | 1회 | `OnCollected` | Bright success chime with sparkle |
| ⬜ | farm_combine_fail | `puff` | 조합 실패 | 1회 | `OnCollected` | Comic puff of smoke, deflating |
| ⬜ | farm_discover | `fanfare` | 새 조합 발견 | 1회 | `FarmLogic` | Triumphant discovery fanfare, short |
| ⬜ | garden_harvest | `soil` | 수확 | 1회 | `HarvestGarden` | Plucking plants from soil, leafy rustle |
| ⬜ | garden_harvest_rare | `chime_bright` | 희귀 수확 | 1회 | `GardenLogic` | Harvest with a golden sparkle chime |
| ⬜ | garden_plant | `soil` | 다시 심기 | 1회 | `FarmPanel` | Seeds pushed into soft soil |

## 7. 둥지 탐험·환경

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ⬜ | nest_discover | `fanfare` | 둥지 발견 | 1회 | `NestLandmark.Celebrate` | Magical light pillar rising, braziers igniting, triumphant |
| ⬜ | nest_barrier_unveil | `magic_hum` | 장막 걷힘 연출 | 1회(길게) | `NestBarrier.Unveil` | Swirling magical wind building up then dissolving into calm |
| ⬜ | storm_wind | `wind_loop` | 폭풍 장막 맞바람 | 루프 | `NestStorm` | Howling storm wind, loopable |
| ⬜ | storm_jolt | `gust` | 난기류 흔들림 | 1회 | `NestStorm` | Sudden turbulent gust thump |
| ✅ | storm_lightning | `dragon_hurt` | 번개 피해(불꽃봉우리·달고원) | 1회 | `NestStorm` | Close lightning crack zap |
| ⬜ | ring_trail_start | `chime_bright` | 링 코스 시작 | 1회 | `RingTrailEvent` | Starting chime, upbeat |
| ⬜ | ring_trail_next | `chime_bright` | 다음 링 | 1회 | `RingTrailEvent` | Short rising ding |
| ⬜ | ring_trail_finish | `fanfare` | 링 코스 완료 | 1회 | `RingTrailEvent.Finish` | Golden victory fanfare, short |
| ⬜ | ring_trail_fail | `tone_negative` | 링 코스 실패 | 1회 | `RingTrailEvent.Fail` | Descending fail tone, soft |
| ⬜ | amb_meadow | 단독 | 초원(집) | 루프 | – | Open meadow with breeze and distant birds, loopable |
| ⬜ | amb_mist_forest | 단독 | 안개숲 | 루프 | `NestLandmark` | Misty enchanted forest, soft magical hum, loopable |
| ⬜ | amb_mirror_lake | 단독 | 거울호수 | 루프 | `NestLandmark` | Calm lake, gentle water lapping, fountain spray, loopable |
| ⬜ | amb_ember_peak | 단독 | 불꽃봉우리 | 루프 | `NestLandmark` | Volcano rumble, bubbling lava, crackling sparks, loopable |
| ⬜ | amb_moon_highland | 단독 | 달고원 | 루프 | `NestLandmark` | High windy plateau at night with crystal chimes, loopable |
| ⬜ | amb_cave | 단독 | 바위동굴 | 루프 | `NestCave` | Cave interior with water drips and echo, loopable |
| ⬜ | amb_river | 단독 | 강·바다 | 루프 | `NestRivers` | Flowing river water, loopable |
| ⬜ | amb_lava_pool | `lava` | 용암 웅덩이 | 루프 | `NestLava` | Bubbling lava pool, loopable |
| ⬜ | amb_brazier | `fire_crackle` | 둥지 화로 | 루프 | `NestPads` | Crackling fire brazier, loopable |
| ⬜ | amb_birds | 단독 | 새 떼 | 루프 | `NestLandmark` | Flock of birds circling and calling |
| ⬜ | amb_flag | 단독 | 마을 깃발 펄럭임 | 루프 | `TribeWorld` | Cloth flag flapping in wind |

## 8. 종족·마을·전쟁

| 상태 | ID | 묶음 | 이벤트 | 종류 | 변형 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|---|
| ⬜ | tribe_greet | `crowd_cheer` | 주민 반김 | 1회 | 종족 3 | `TribeWorld` | Villagers cheering happily |
| ⬜ | tribe_flee | `crowd_panic` | 주민 도망 | 1회 | 종족 3 | `TribeWorld` | Villagers screaming and running away |
| ⬜ | tribe_knockdown | `body_thud` | 주민 넘어짐 | 1회 | – | `KnockDown` | Person knocked over, thud and grunt |
| ⬜ | tribe_trample | `step_heavy` | 짓밟기 | 1회 | – | `Trample` | Heavy stomp crushing wood and dirt |
| ⬜ | soldier_shoot | `ranged_fire` | 병사 사격 | 1회 | 인간 활·오크 창·엘프 저격 | `TribeWorld.Fire` | (오크) Heavy spear thrown with a grunt |
| ⬜ | soldier_melee | 단독 | 근접 공격 | 1회 | – | `Melee` | Sword and shield clash |
| ⬜ | tribe_flag_flash | `chime_bright` | 호감도 변화 | 1회 | 오름·내림 | `TribeWorld` | Short rising chime / short falling tone |
| ⬜ | tribe_herd_angry | `shout` | 가축 도둑맞아 화남 | 1회 | – | `TribeHerds` | Angry herder shouting |
| ⬜ | quest_beacon | `fire_crackle` | 봉화 연기 | 루프 | – | `TribeWorld.Quests` | Smoky signal fire crackling, loopable |
| ⬜ | quest_talk | `chime_bright` | 대화 시작 | 1회 | – | `StartTalk` | Gentle attention chime |
| ⬜ | quest_start | `horn` | 임무 시작 | 1회 | – | `StartHelp` | Short determined horn call |
| ⬜ | quest_complete | `fanfare` | 임무 완료 | 1회 | – | `Complete` | Village celebration cheer with bright fanfare |
| ⬜ | war_horn | `horn` | 습격·웨이브 도착 | 1회 | 종족 3 | `SpawnWave` | War horn blast in the distance |
| ⬜ | war_breach | `crash_break` | 마을 뚫림 | 1회 | – | `Breach` | Wooden gate smashing, alarm bell |
| ⬜ | tower_fire | `ranged_fire` | 방어탑 발사 | 1회 | 발리스타·뼈창·빛 수정 | `FireBolt` | (인간) Ballista firing, heavy twang |
| ⬜ | tower_hit | `crash_break` | 방어탑 피해 | 1회 | – | `DamageTower` | Stone and timber cracking under impact |
| ⬜ | tower_collapse | `crash_break` | 방어탑 무너짐 | 1회 | – | `Collapse` | Tower collapsing, rubble crashing down |
| ⬜ | war_capture | `fanfare` | 기지 점령·탈환 | 1회 | 점령·잃음 | `TribeWorld.WarMap` | Victory horn / defeat drum |
| ⬜ | alliance_envoy | `horn` | 사절 도착 | 1회 | – | `NestEnvoys` | Respectful procession footsteps with soft horn |
| ⬜ | alliance_accept | `fanfare` | 동맹 수락 | 1회 | – | `AcceptAlliance` | Crowd cheering with banner fanfare |
| ⬜ | alliance_decline | `shout` | 동맹 거절 | 1회 | – | `DeclineAlliance` | Disappointed murmur |
| ⬜ | alliance_banner | `fanfare` | 수호 깃발 오름 | 1회 | – | `NestGuardianStandard` | Banner unfurling with majestic swell |
| ⬜ | offering | `chime_bright` | 제물 도착 | 1회 | – | `TickOfferings` | Gifts placed on a stone altar, gentle chime |

## 9. 업그레이드

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ⬜ | upgrade_open | `ui_swoosh` | 업그레이드 창 열기·닫기 | 1회 | `UpgradePanel` | Ancient book page turning with magical hum |
| ⬜ | upgrade_select | `ui_click` | 노드 선택 | 1회 | `UpgradePanel` | Soft stone click |
| ⬜ | upgrade_buy | `chime_bright` | 업그레이드 구매 | 1회 | `UpgradePanel.OnBuy` | Powerful magical upgrade chime, rising |
| ⬜ | upgrade_denied | `tone_negative` | 재화 부족 | 1회 | `UpgradePanel.OnBuy` | Dull muted negative thud |

## 10. UI·메뉴

| 상태 | ID | 묶음 | 이벤트 | 종류 | 위치 | 프롬프트 |
|---|---|---|---|---|---|---|
| ⬜ | ui_click | `ui_click` | 버튼 누름 | 1회 | 공통 | Soft wooden UI click |
| ⬜ | ui_open | `ui_swoosh` | 창 열기 | 1회 | 공통 | Soft paper swoosh opening |
| ⬜ | ui_close | `ui_swoosh` | 창 닫기 | 1회 | 공통 | Soft paper swoosh closing |
| ⬜ | ui_tab | `ui_click` | 탭 전환 | 1회 | `CodexPanel` 등 | Light page flip |
| ⬜ | ui_fly | `gust` | 비행 시작 버튼 | 1회 | `NestUI` | Wind gust with eager dragon chirp |
| ⬜ | ui_result | 단독 | 비행 결과 창 | 1회 | `FlightResultPanel` | Short summary jingle, warm |
| ⬜ | ui_gauge_fill | 단독 | 배고픔 게이지 차오름 | 루프(짧게) | `FlightResultPanel` | Soft rising fill tick |
| ⬜ | ui_pause | `ui_swoosh` | 일시정지·재개 | 1회 | `PauseMenu` | Muffled soft whoosh |
| ⬜ | hud_low_breath | `warn_pulse` | 숨 부족 깜빡임 | 반복 | `FlightHUD` | Muffled tense heartbeat-like pulse |
| ⬜ | hud_hp_hit | 단독 | 체력바 흔들림 | 1회 | `FlightHUD` | (flight_hurt와 함께 재생, 따로 안 만들어도 됨) |

## 생성 기록

| 날짜 | 묶음 | 파일 (`Assets/_Project/Resources/Audio/Dragon/`) | 상태 |
|---|---|---|---|
| 2026-12-04 | `wing_leather` | `sfx_wing_leather_{hatchling,juvenile,adult}_{01,02}.mp3` (단계 3 × 테이크 2, 0.8·1.0·1.3초) | 🎧 게임 연결 · 01=평소 비행 날갯짓·정지 비행·실패, 02=빠르게 연달아 칠 때(0.4초 안)·이륙 |
| 2026-12-04 | `magic_shot` | `sfx_magic_shot_{fire,water,rock,seed}.mp3` (0.9초) | 🎧 게임 연결 · 모아 쏘면 크고 낮게 |
| 2026-12-04 | `magic_impact` | `sfx_magic_impact_{fire,water,rock,seed}.mp3` (1.2초) | 🎧 게임 연결 · 맞은 자리에서 3D로 |
| 2026-12-05 | `magic_hum` | `sfx_magic_hum_charge_{start,loop}.mp3` (시작 0.8초, 모으는 중 3초 루프), `sfx_magic_hum_charge_full.wav` (0.8초) | 🎧 확정 대기 · 다 모음은 "너무 얇다"는 의견으로 묵직한 시안 B를 골라 1.5초 → 0.8초로 다듬음(끝 0.3초 페이드아웃, 재생성 없이 편집해서 wav) · 🎧 게임 연결: 모으기 시작에 시작 소리, 모으는 동안 루프가 커지고 높아짐, 다 모은 순간 한 번 · 쏘면 루프를 끊고 발사 소리가 이어 받음 |
| 2026-12-05 | `water_jet` | `sfx_water_jet_{start,loop,hit}.mp3` (시작 1초, 뿜는 중·맞는 곳 3초 루프) | 🎧 확정 대기 · 뿜는 중은 "쿠오오옹" 시안 A로 교체 · 끝 소리(`stop`)는 뺌 · 🎧 게임 연결: 시작 소리 뒤 뿜는 중 루프, 물줄기가 닿는 동안 닿은 자리에서 맞는 곳 루프(3D, 세게 닿을수록 크게), 멈추면 0.2초에 잦아듦 |
| 2026-12-05 | `wind_loop` | `sfx_wind_loop_{slow,mid,fast}.mp3` (각 4초 루프, 속도에 따라 섞어 씀) | 🎧 게임 연결 · 비행 중 속도로 세 소리를 섞음(4 m/s부터 들리고 12 m/s 느림 → 41 m/s 중간 → 70 m/s 빠름), 물속·땅에서는 잦아듦 |

생성 방법: ElevenLabs Sound Generation API(`/v1/sound-generation`, prompt_influence 0.6, mp3 44.1kHz 128kbps). 루프 소리는 `loop: true`(모델 `eleven_text_to_sound_v2`)로 앞뒤가 이어지게 만듦. 길이만 바꿀 때는 다시 생성하지 않고 편집함: Windows 미디어 변환(WinRT MediaTranscoder)으로 mp3 → wav, 잘라서 끝을 페이드아웃한 뒤 16비트 wav로 저장(Unity는 wav를 같은 이름으로 불러옴). 프롬프트 끝에 `isolated game sound effect, no music`을 붙임.

## 남은 준비

- 1회 재생은 `Sfx.Play`, 이어지는 소리는 `Sfx.Loop`(`Core/SfxLoop.cs`: 볼륨을 부드럽게 올리고 내림, 일시정지 따라 멈춤, 3D 위치)로 냅니다.
- 설정 메뉴에 볼륨 항목(전체·효과음·환경음)이 없습니다.
- 위 "위치" 칸의 이벤트·메서드가 소리를 연결할 지점입니다.
