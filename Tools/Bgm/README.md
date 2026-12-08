# 배경음악 직접 작곡 (R-386)

ElevenLabs 음악 기능이 유료 플랜 전용이라, 음을 코드로 적어 합성한다. 필요한 것은 Python과 numpy뿐이다.

```powershell
python Tools/Bgm/songs.py <출력 폴더>          # 세 곡 모두
python Tools/Bgm/songs.py <출력 폴더> nest     # 한 곡만 (nest · flight · war)
```

- `synth.py`: 악기(기타·하프·플루트·호른·현악·셀레스타·북 등)를 배음 합성으로 만들고, 리버브를 걸고, 곡 끝에서 넘친 울림을 앞에 더해 끊김 없이 반복되게 한다.
- `songs.py`: 장면별 곡. 코드 진행은 `prog`, 선율은 마디마다 `(박, 길이, MIDI 음)` 목록이다. 악기 크기는 `note(..., gain)`으로 정한다.
  - 둥지: F장조, 75 BPM, 16마디
  - 비행: D장조, 110 BPM, 32마디
  - 전투: D단조, 140 BPM, 32마디
- `songs2.py`: 비행·전투 다시 뽑기(비행 B 켈틱 6/8, 비행 C 영화풍, 전투 B 3+3+2 질주, 전투 C 묵직한 대작풍). `python Tools/Bgm/songs2.py <출력 폴더> [flight_b flight_c war_b war_c]`
- 결과 wav(44.1 kHz 스테레오)는 "드래곤 효과음 시안" 페이지의 배경음악 칸에서 듣는다. 고른 뒤 게임에 넣는다.
