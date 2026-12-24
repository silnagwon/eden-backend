# 자동 배포

1. `main` 에 푸시되면 `.github/workflows/deploy.yml` 이 서버를 빌드해 GitHub 릴리스(`server-<번호>`)로 올린다.
2. 배포 서버의 `eden-deploy.timer` 가 1분마다 최신 릴리스를 확인해 내려받는다.
3. 접속자가 없으면 서버를 새 버전으로 재시작한다. 접속자가 있으면 모두 나갈 때까지 미룬다.
4. 새 버전이 실행되지 않으면 직전 버전으로 되돌린다.

`ConsoleApp1/` 이 바뀌지 않은 푸시는 배포하지 않는다.

## 설치 (서버에서 한 번만)

```bash
git clone --depth 1 https://github.com/silnagwon/eden-backend.git ~/eden-setup
sudo bash ~/eden-setup/deploy/install.sh
```

`deploy/` 안의 파일은 자동으로 갱신되지 않는다. 고쳤으면 서버에서 `git pull` 후 `install.sh` 를 다시 실행한다.

## 자주 쓰는 명령 (서버에서)

| 할 일 | 명령 |
| --- | --- |
| 배포 기록 보기 | `journalctl -t eden-deploy -n 50` |
| 지금 버전 확인 | `readlink /opt/eden/current` |
| 접속자가 있어도 바로 배포 | `sudo eden-deploy --now` |
| 자동 배포 끄기 / 켜기 | `sudo systemctl disable --now eden-deploy.timer` / `sudo systemctl enable --now eden-deploy.timer` |

이전 버전으로 되돌리려면 GitHub Actions 탭에서 그 버전의 Deploy 실행을 Re-run 한다.
