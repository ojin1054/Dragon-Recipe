# 빌드·성능 (Build)

[← 현황판](README.md)

## 남은 일 · 예정 · 보류

- ✅ [R-098](#r-098) 게임에 맞춘 성능 최적화 적용 — Frame Debugger·Profiler로 실측 필요, 지형 묶기는 메시 Read/Write 필요(확인 필요). `World` 아래 움직이는 오브젝트는 스크립트를 붙이거나 밖에 둬야 함(규칙).
- ✅ [R-195](#r-195) APK 자동 빌드 후 구글 드라이브 업로드 — 다음 빌드 때 드라이브 수정 시각·링크 유지 확인
- ✅ [R-203](#r-203) APK 빌드 실패 수정 (읽기 전용 폴더) — 빌드 중 읽기 전용을 붙이는 주체 미확인(재발 시 `attrib -r ... /s /d`), Defender 예외 추가는 사용자가 직접 할 일, APK가 734.9MB로 커진 원인 조사 제안(미답)
- 🔧 [R-207](#r-207) APK 빌드·드라이브 업로드 실행 — 샌드박스 밖에서 다시 빌드하거나 사용자가 직접 `build-apk.ps1 -Background` 실행. 이 세션에서는 성공한 빌드가 없음.
- ✅ [R-345](#r-345) Steam PC가 본 플랫폼, APK는 테스트용 — 에디터에서 "PC(Windows)로 전환"을 한 번 눌러야 함(오래 걸림), PC 입력·UI 크기 확인 필요
- ✅ [R-221](#r-221) 빌드 오류 확인 (Gradle AccessDenied) — 해제 후 재빌드 성공 여부는 이 세션에서 확인 안 함.
- ✅ [R-378](#r-378) 웹(WebGL) 빌드로 링크 공유 — itch.io 업로드는 사용자가 직접, 웹용 품질 낮추기·조작 확인은 안 함, CS2011이면 VBCSCompiler 끄고 재빌드

## 결정 · 규칙

- [R-378](#r-378) 웹 빌드는 테스트 공유용이다. 에디터 플랫폼을 바꾸지 않고 복사본(`%LOCALAPPDATA%\DragonRecipeWeb`)에서만 빌드하며, 웹 설정은 PC 게임에 영향을 주지 않게 웹 전용 설정에만 둔다.
- [R-345](#r-345) 이 게임의 본 플랫폼은 Steam PC(Windows)다. 에디터는 늘 Windows로 두고, Android APK는 테스트용으로 프로젝트 복사본에서만 빌드한다(에디터 플랫폼을 바꾸지 않는다).

## 기록 (요청일 순)

### R-053 앱 이름·패키지 이름 설정
- 상태: ✅ 완료
- 요청일: 2026-11-27 (세션 S4)
- 요청: 패키지 이름과 앱 이름을 직접 넣어 달라
- 처리: ProjectSettings.asset에 Product Name `Dragon Recipe`, Company `Gyujin`, 패키지 `com.gyujin.dragonrecipe`(Android·PC·iOS 공통) 설정
- 커밋: 513984a

### R-054 가로 화면 고정
- 상태: ✅ 완료
- 요청일: 2026-11-27 (세션 S4)
- 요청: 가로 화면으로만 고정
- 처리: Portrait / Portrait Upside Down 끄고 Landscape Left/Right만 켜 둠(180° 회전은 따라감)
- 커밋: 513984a

### R-055 Dragon Recipe 메뉴에서 APK 빌드
- 상태: ✅ 완료
- 요청일: 2026-11-27 (세션 S4)
- 요청: 유니티 상단 Dragon Recipe 메뉴에서 APK를 빌드할 수 있게. 이후 "Build Android APK만 남겨줘"
- 처리: AndroidBuilder.cs에 Build Android APK 메뉴 추가(씬 저장 확인 → Android 전환 → `Builds/Android/DragonRecipe.apk` 빌드 → 폴더 열기). 처음 넣었던 Build And Run 항목은 요청에 따라 삭제
- 커밋: 513984a

### R-098 게임에 맞춘 성능 최적화 적용
- 상태: ✅ 완료
- 요청일: 2026-11-28 (세션 S2)
- 요청: 최적화 기법을 지금 게임에 맞게 적용.
- 처리: `TintCache.cs`(색별 공유 머티리얼로 SRP Batcher), `WorldBatcher.cs`(지형 런타임 정적 배칭, 스크립트·물리 붙은 것 제외), 모바일 HDR 끔, `FlightHUD` 숫자 0.1초 간격 갱신, `DragonSkills` RaycastNonAlloc. `PerformanceTests.cs`.
- 커밋: 4b1e7b6
- 남은 일: Frame Debugger·Profiler로 실측 필요, 지형 묶기는 메시 Read/Write 필요(확인 필요). `World` 아래 움직이는 오브젝트는 스크립트를 붙이거나 밖에 둬야 함(규칙).

### R-195 APK 자동 빌드 후 구글 드라이브 업로드
- 상태: ✅ 완료
- 요청일: 2026-11-29 (세션 S4)
- 요청: 빌드해서 나온 APK를 지정한 구글 드라이브 폴더에 올리는 자동화. rclone 대신 PowerShell로, 링크 파일 덮어쓰기 방식 문의
- 처리: 처음 rclone 방식으로 만들었다가 데스크톱용 Google Drive + PowerShell 복사로 변경. Tools/build-apk.ps1(빌드+업로드), Tools/upload-apk.ps1(업로드만), Tools/drive-folder.txt(.gitignore, `G:\내 드라이브\게임\드래곤 레시피`). Drive 폴더에는 항상 `DragonRecipe.apk`로 덮어써 링크 유지, 로컬 Builds/Android에는 날짜·커밋 붙은 파일. 메뉴 `Build APK + 드라이브 업로드`. 사용자가 데스크톱 Drive 설치·폴더 확인함
- 커밋: 1293dda
- 남은 일: 다음 빌드 때 드라이브 수정 시각·링크 유지 확인

### R-196 백그라운드 빌드
- 상태: ✅ 완료
- 요청일: 2026-11-29 (세션 S4)
- 요청: 백그라운드에서 돌 수 있게
- 처리: `build-apk.ps1 -Background` 및 메뉴 `백그라운드 빌드 + 드라이브 업로드`. 프로젝트를 `%LOCALAPPDATA%\DragonRecipeBuild`에 복사해 숨은 Unity로 빌드, 완료 시 작업 표시줄 알림, `Builds/Android/background.log`. 중복 실행 차단. 어떤 ps1을 실행할지 질문에는 build-apk.ps1이라고 안내
- 커밋: 1293dda (확인 필요)

### R-203 APK 빌드 실패 수정 (읽기 전용 폴더)
- 상태: ✅ 완료
- 요청일: 2026-11-29 (세션 S4)
- 요청: APK 빌드가 안 되니 확인해 봐 → 스크린샷과 함께 "안돼", "빌드 오류가 또 나고 있어"
- 처리: Gradle `mergeReleaseNativeLibs`의 arm64-v8a, Burst `Temp\BurstOutput`, `packageRelease\tmp` 폴더 삭제 실패를 차례로 추적. 처음엔 Defender·남은 Gradle 데몬 의심, 최종 원인은 Library·Temp 폴더의 읽기 전용 속성. AndroidBuilder.cs가 빌드 전 `Library\Bee\Android`, `Temp` 아래 읽기 전용 해제 후 Gradle launcher/unityLibrary build와 BurstOutput 삭제
- 커밋: fbe5f5c
- 남은 일: 빌드 중 읽기 전용을 붙이는 주체 미확인(재발 시 `attrib -r ... /s /d`), Defender 예외 추가는 사용자가 직접 할 일, APK가 734.9MB로 커진 원인 조사 제안(미답)

### R-207 APK 빌드·드라이브 업로드 실행
- 상태: 🔧 미완
- 요청일: 2026-11-29 (세션 S5)
- 요청: "지금 빌드", 실패 후 "끄고 다시 빌드"(남은 컴파일 서버 종료 후 재빌드).
- 처리: 1·2차는 VBCSCompiler(PID 33028)가 `DragonRecipe.Runtime.rsp`를 못 열어 CS2011로 실패. 서버 종료 후 3차는 컴파일·IL2CPP 통과, Gradle 단계에서 `launcher` 폴더를 못 찾아(errno 3) 실패. 샌드박스의 파일 접근 제한을 원인으로 추정(확인 필요). 드라이브에는 아무것도 올라가지 않음.
- 남은 일: 샌드박스 밖에서 다시 빌드하거나 사용자가 직접 `build-apk.ps1 -Background` 실행. 이 세션에서는 성공한 빌드가 없음.

### R-221 빌드 오류 확인 (Gradle AccessDenied)
- 상태: ✅ 완료
- 요청일: 2026-11-29 (세션 S5)
- 요청: "빌드 오류 나고 있어", "빌드 오류나니까 확인해".
- 처리: 처음엔 Gradle 데몬(PID 8060)이 폴더를 잡은 것으로 추정해 수동 명령 안내. 다시 보니 `Library\Bee\Android\Prj\IL2CPP\Gradle` 안 719개 항목이 읽기 전용이라 `mergeReleaseNativeLibs`가 `arm64-v8a`를 못 지운 것이 원인이어서 읽기 전용 속성만 해제. 둥지 코드와는 무관.
- 커밋: (이후 fbe5f5c "APK 빌드 전 읽기 전용 풀기…"가 이 문제를 스크립트로 처리한 것으로 보임, 확인 필요)
- 남은 일: 해제 후 재빌드 성공 여부는 이 세션에서 확인 안 함.

### R-337 Windows용 게임 exe 빌드
- 상태: ✅ 완료
- 요청일: 2026-12-04
- 요청: 게임 exe를 만들 수 있는지. 빌드가 끝나면 exe 폴더를 열어 달라.
- 처리: Dragon Recipe 메뉴에 "Build Windows exe"(`Editor/WindowsBuilder.cs`), 에디터 없이 쓰는 `Tools/build-exe.ps1`을 추가했다. 스크립트는 마지막 커밋의 Assets·Packages·ProjectSettings를 `%LOCALAPPDATA%\DragonRecipeExe` 복사본으로 꺼내 빌드한다(원래 프로젝트의 Android 플랫폼을 바꾸지 않고, 열린 에디터·다른 세션이 고치는 중인 파일과 부딪히지 않게). `-WorkingCopy`면 커밋 안 한 변경까지, `-Background`면 숨은 창에서 빌드하고 알림. 결과는 `Builds/Windows/DragonRecipe_날짜_시각_커밋/DragonRecipe.exe`(폴더째 있어야 실행됨)와 같은 이름의 .zip(다른 PC로 보낼 때). 처음에는 작업 폴더를 그대로 복사했다가 다른 세션이 반쯤 고친 `UpgradeLogicTests.cs` 때문에 컴파일이 깨져, 기본을 커밋 기준으로 바꿨다. zip은 Compress-Archive가 백신 검사 등으로 잠깐 열린 파일에서 실패해서 Windows 내장 tar로 묶는다. 첫 빌드 0df134e 기준: 폴더 166.7 MB, zip 50.2 MB, 빌드 2분 9초(복사본 첫 임포트 제외). 띄워 보니 창이 뜨고 Player.log에 오류 없음(게임 안을 직접 플레이해 보지는 않음).
- 커밋: (이 항목을 완료로 바꾼 커밋과 같음)
- 남은 일: 아이콘·창 모드·해상도 같은 PC용 설정은 손대지 않음(Android 설정 그대로). Steam 배포 준비는 별도.

### R-345 Steam PC가 본 플랫폼, APK는 테스트용
- 상태: ✅ 완료 📌 결정/규칙
- 요청일: 2026-12-04
- 요청: 이 게임은 기본적으로 Steam용이라 PC 기준으로 맞추고, 테스트용으로 Android APK를 번갈아 빌드할 수 있어야 한다.
- 처리: 에디터(원래 프로젝트)는 늘 Windows로 두고, APK는 플랫폼을 바꾸지 않고 프로젝트 복사본(`%LOCALAPPDATA%\DragonRecipeBuild`, 늘 Android)에서만 빌드한다. 그래서 exe와 APK를 번갈아 빌드해도 플랫폼 전환·재임포트가 없다. `AndroidBuilder`의 "Build Android APK (테스트용)"·"Build APK + 드라이브 업로드" 메뉴는 이제 `Tools/build-apk.ps1`을 숨은 창에서 돌리고(끝나면 알림), 스크립트는 늘 복사본에서 빌드한다(중복이던 "백그라운드 빌드 + 드라이브 업로드" 메뉴는 뺌). "Dragon Recipe → PC(Windows)로 전환" 메뉴를 추가했다(이미 Windows면 회색). "Build Windows exe"는 묻는 창 없이 바로 빌드한다. PC 화면 설정(`WindowsBuilder.ApplyPcSettings`, 전환·빌드 때마다 적용): 모니터 해상도의 테두리 없는 전체 화면으로 시작, Alt+Enter로 창 모드(1280×720, 크기 조절 가능), 두 번 실행해도 창 하나.
- 커밋: (이 항목을 완료로 바꾼 커밋과 같음)
- 후속(2026-12-04): 에디터에서 "Build Windows exe"가 `Temp\BurstOutput	empburstlibs\arm64-v8a ... Access denied`로 실패. R-203과 같은 원인(빌드 임시 폴더에 '읽기 전용' 속성이 붙어 Burst가 못 지움)인데 Windows 빌드에는 빌드 전 정리가 없었다. `WindowsBuilder`도 빌드 전에 `AndroidBuilder.ClearStaleGradleLibs`를 부르게 하고, 읽기 전용 풀기 범위를 `Library/Bee` 전체·`Temp`로 넓혔다.
- 후속(2026-12-04, R-349~352 테스트 APK): 복사본(`%LOCALAPPDATA%\DragonRecipeBuild`) 빌드가 두 번 실패했다. 컴파일은 통과했고, 지난 빌드가 남긴 `Library\Bee\artifacts\Android\Split` 파일과 Burst 출력이 "이미 있음"으로 막았다. 복사본의 `Library\Bee\artifacts\Android`·`Library\BurstCache`·`Temp`를 지우고 다시 빌드해서 성공(52.3 MB, 드라이브 `게임\드래곤 레시피\DragonRecipe.apk`에 덮어씀). 이어서 `Tools/build-apk.ps1`이 빌드 전에 복사본의 `Temp`·`Library\Bee\artifacts\Android\Split`·`AsyncPluginsFromLinker`를 (읽기 전용을 풀고) 지우게 했다. 그래도 로그에 IOException이 나오며 실패하면 첫 로그를 `build-first-try.log`로 남기고, Android 산출물 전체와 `Library\BurstCache`까지 비운 뒤 한 번 더 빌드한다(처음부터라 몇 분 더 걸린다).
- 남은 일: 열려 있는 에디터에서 "PC(Windows)로 전환"을 한 번 눌러야 한다(처음 한 번은 다시 임포트하느라 오래 걸림). 누른 뒤 저장되는 ProjectSettings 변경은 커밋할 것. 입력(키보드·마우스·패드)과 UI 크기가 PC에 맞는지는 따로 확인 필요. Steamworks 연동·아이콘은 아직 없음.

### R-378 웹(WebGL) 빌드로 링크 공유
- 상태: ✅ 완료 📌 결정/규칙
- 요청일: 2026-12-07
- 요청: 웹으로 공유해서 실행할 수 있는지, 기존 게임에 영향이 가는지 물음. 이어서 "너가 알아서 해줘", 빌드가 끝나면 itch.io에 올리는 방법도 알려 달라.
- 처리: Unity Hub CLI로 6000.3.27f1에 Web Build Support 모듈을 설치했다. `Editor/WebBuilder.cs`(메뉴 "Dragon Recipe → Build Web (테스트 공유용)", 배치용 `BuildWebBatch`)와 `Tools/build-web.ps1`을 추가했다. exe 빌드처럼 마지막 커밋(`-WorkingCopy`면 지금 파일)을 `%LOCALAPPDATA%\DragonRecipeWeb` 복사본으로 꺼내 늘 WebGL로 빌드하므로, 원래 프로젝트의 플랫폼(Windows)과 PC 설정은 그대로다(복사본이 아니면 `BuildWebBatch`가 빌드를 거부한다). 웹 설정은 `PlayerSettings.WebGL`에만 둔다: gzip + Decompression Fallback(itch.io·GitHub Pages처럼 압축 헤더를 못 붙이는 곳에서도 열림), 데이터 캐싱. 기본 템플릿은 `autoSyncPersistentDataPath`가 주석이라 새로 고치면 세이브(`persistentDataPath`)가 사라져서, 빌드 후 index.html에서 그 줄을 켠다. 결과는 `Builds/Web/DragonRecipe_날짜_시각_커밋/`과 같은 이름의 .zip(index.html이 zip 맨 위, itch.io에 그대로 올림). `-Serve`는 마지막 웹 빌드를 `http://localhost:8765`로 띄운다. 첫 빌드(2467a0d + 작업 중 파일): zip 35.6 MB, 복사본 첫 임포트 포함 약 13분. 로컬 서버로 띄워 둥지 화면이 뜨고 콘솔 오류가 없는 것까지 확인했다. itch.io 업로드 절차(Kind HTML, "played in the browser" 체크, 1280×720, Fullscreen 버튼, Restricted 비밀번호 공유, Pricing은 No payments, 개발 중이라 Release status는 In development)를 안내했다.
- 커밋: 2d63432
- 후속(2026-12-07): itch.io 안내 중 실제 크기에 맞게 Embed 크기를 960×640(게임 화면 960×600 + 아래 Unity 줄 38px)으로 정정했다. 웹에서 (1) 한글이 하나도 안 보이고 (2) PC 브라우저에서도 모바일 조이스틱·버튼이 보였다. (1) UI가 기본 글꼴(LegacyRuntime)이라 PC·안드로이드는 운영체제 한글 글꼴로 대신 그리는데 브라우저 안에서는 그게 안 된다. Noto Sans KR 가변 글꼴을 굵기 500으로 고정하고 라틴·기호·한글 11,172자만 남긴 `Tools/WebFont/NotoSansKR-Medium.ttf`(2.5 MB, OFL)를 만들고, `build-web.ps1`이 복사본에만 `Resources/WebFont`로 넣은 뒤 씬·프리팹의 기본 글꼴 참조와 코드의 `GetBuiltinResource<Font>("LegacyRuntime.ttf")`를 그 글꼴로 바꾼다(21개 파일, 원래 프로젝트는 그대로). (2) `MobileControlsVisibility`가 `Touchscreen.current`만 있어도 켜는데 PC 브라우저도 터치 장치를 알리는 경우가 많아서, 웹에서는 `Application.isMobilePlatform`(휴대폰·태블릿 브라우저)일 때만 보이게 했다(`#if UNITY_WEBGL`, PC·APK 동작은 그대로). 다시 빌드할 때 다른 세션이 띄운 C# 컴파일 서버(VBCSCompiler)가 복사본의 `.rsp`를 못 열어 CS2011로 세 번 실패했고(R-207과 같은 증상), 사용자 허락을 받아 서버를 끈 뒤 성공했다. 새 빌드 `DragonRecipe_20261207_2107_55751aa.zip`(36.6 MB)에서 둥지 화면 "비행 나가기"와 설정 창 한글, 조이스틱이 안 보이는 것까지 확인했다. `build-web.ps1`이 컴파일 오류를 "모듈 없음"으로 잘못 알리던 판별도 고쳤다.
- 남은 일: itch.io 가입·업로드는 사용자가 직접 한다. 빌드가 CS2011로 실패하면 VBCSCompiler를 끄고 다시 빌드한다. 비행·조작·성능, 새로 고침 뒤 세이브 유지는 브라우저에서 직접 확인하지 않았다. 웹에서 느리면 웹 전용 품질 단계·URP 에셋을 따로 만든다(공용 설정은 건드리지 않음). 모바일 브라우저는 대상이 아니다.

## 질문 (구현 요청 아님)

### R-052 안드로이드 APK 만드는 방법
- 상태: 💬 질문
- 요청일: 2026-11-27 (세션 S4)
- 요청: 안드로이드 APK를 만들려면 어떻게 하는지 물음
- 처리: Build Profiles에서 Android 전환, Player Settings(앱 이름·패키지·IL2CPP 등), Build/Build And Run, AAB·Keystore 주의점 안내

### R-206 빌드 후 구글 드라이브 배포 가능 여부
- 상태: 💬 질문
- 요청일: 2026-11-29 (세션 S5)
- 요청: 여기서 빌드하고 구글 드라이브에 배포하라고 하면 할 수 있는지, `Tools/build-apk.ps1` 방식으로 가능한지.
- 처리: 가능하다고 답함. `AndroidBuilder.BuildApkBatch`, Unity 6000.3.27f1, `Tools/drive-folder.txt`의 `G:\내 드라이브\게임\드래곤 레시피` 확인. `.\Tools\build-apk.ps1 -Background`는 프로젝트 복사본에서 빌드하고 `DragonRecipe.apk`로 덮어써서 공유 링크 유지.
