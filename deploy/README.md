# 자동 배포 (무중단)

1. `main` 에 푸시되면 `.github/workflows/deploy.yml` 이 서버를 빌드해 GitHub 릴리스(`server-<번호>`)로 올린다.
2. 배포 서버의 `eden-deploy.timer` 가 1분마다 최신 릴리스를 확인해 내려받는다.
3. 새 버전을 `eden@<태그>` 로 띄운다. 옛 버전과 **같은 7777 포트를 함께** 연다. (`SO_REUSEPORT`)
4. 새 버전이 정상이면 옛 버전을 stop 한다. 옛 버전은 정리 모드로 들어간다.
   - 새 접속을 받지 않는다. 이후 접속은 모두 새 버전으로 간다.
   - 게임 중이 아닌 플레이어(로비, 대기실)는 연결을 끊는다. 다시 접속하면 새 버전으로 간다.
   - 진행 중인 게임은 끝날 때까지 두고, 모두 끝나면 스스로 종료한다. 1시간이 지나면 남은 게임이 있어도 종료한다.
5. 새 버전이 실행되지 않으면 새 버전만 끈다. 옛 버전은 그대로라 되돌릴 일이 없다.

`ConsoleApp1/` 이 바뀌지 않은 푸시는 배포하지 않는다.

## 설치 (서버에서 한 번만)

**이 무중단 배포 코드가 `main` 에 들어간 뒤에 설치한다.** 그 전 릴리스(`server-1.1` 등)는 포트를 함께 열지 못해서,
그 버전으로 옮겨진 뒤에는 다음 배포가 실패한다.

```bash
git clone --depth 1 https://github.com/silnagwon/eden-backend.git ~/eden-setup
sudo bash ~/eden-setup/deploy/install.sh
```

설치 뒤 첫 배포는 옛 방식 서비스(`eden`)를 멈추고 `eden@<태그>` 로 옮긴다. 이때만 진행 중인 게임이 사라지므로
접속이 모두 끊길 때까지 기다린다. 바로 옮기려면 `sudo eden-deploy --force`.

`deploy/` 안의 파일은 자동으로 갱신되지 않는다. 고쳤으면 서버에서 `git pull` 후 `install.sh` 를 다시 실행한다.

## 자주 쓰는 명령 (서버에서)

| 할 일 | 명령 |
| --- | --- |
| 배포 기록 보기 | `journalctl -u eden-deploy -n 50` |
| 지금 버전 확인 (정리 중인 옛 버전 포함) | `systemctl list-units 'eden@*'` |
| 서버 로그 보기 | `journalctl -u 'eden@*' -f` |
| 실패한 버전 다시 시도 | `sudo eden-deploy --force` |
| 정리 중인 옛 버전을 바로 끄기 (남은 게임은 사라짐) | `sudo systemctl kill -s INT eden@<태그>` |
| 자동 배포 끄기 / 켜기 | `sudo systemctl disable --now eden-deploy.timer` / `sudo systemctl enable --now eden-deploy.timer` |

이전 버전으로 되돌리려면 GitHub Actions 탭에서 그 버전의 Deploy 실행을 Re-run 한다. (새 태그로 다시 올라가 같은 방식으로 배포된다)

## 주의

- 정리 중인 버전이 있으면 서버 재부팅이 최대 1시간 걸릴 수 있다. 급하면 위의 "바로 끄기" 를 먼저 한다.
- 서버 메모리(1GB)에서 두 버전이 잠깐 함께 돈다. 정리 중인 버전은 게임 중인 플레이어만 들고 있다.
- 로비 플레이어를 끊는 것이므로, 클라이언트가 끊기면 다시 접속하도록 되어 있어야 매끄럽다.
