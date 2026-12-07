# 웹 빌드용 한글 글꼴

`NotoSansKR-Medium.ttf`는 웹(WebGL) 빌드에만 들어간다. 브라우저 안에서는 운영체제 글꼴(맑은 고딕 등)을 빌려 쓸 수 없어서,
UI의 기본 글꼴(LegacyRuntime)로는 한글이 하나도 안 보인다. `Tools/build-web.ps1`이 웹 빌드 복사본에만 이 글꼴을 넣고
씬·프리팹·코드의 기본 글꼴을 이것으로 바꾼다. 원래 프로젝트와 PC·APK 빌드는 그대로다.

- 원본: Noto Sans KR (가변 글꼴 `NotoSansKR-VF.ttf`)에서 굵기 500(Medium)으로 고정하고, 라틴·기호·한글 자모·완성형 한글 11,172자만 남김 (fontTools)
- © 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source'.
- 라이선스: SIL Open Font License 1.1 (https://openfontlicense.org) — 게임에 넣어 배포해도 되고, 글꼴 파일만 따로 팔 수는 없다.
