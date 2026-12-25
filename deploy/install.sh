#!/usr/bin/env bash
# 배포 서버에 자동(무중단) 배포를 설치한다. 서버에서 한 번만 실행하면 된다. (다시 실행해도 안전하다)
# 설치 뒤 첫 배포에서 옛 방식 서비스(eden)를 eden@<태그> 로 옮긴다. 이때만 접속자가 없을 때까지 기다린다.
set -euo pipefail

BASE=/opt/eden
cd "$(dirname "$0")"

[[ $EUID == 0 ]] || { echo "sudo 로 실행하세요." >&2; exit 1; }
id eden >/dev/null || { echo "eden 계정이 없습니다. (eden@.service 가 이 계정으로 실행한다)" >&2; exit 1; }

mkdir -p "$BASE/releases"
install -m 755 eden-deploy.sh /usr/local/bin/eden-deploy
install -m 644 eden@.service eden-deploy.service eden-deploy.timer /etc/systemd/system/

# 예전 install.sh 가 eden 서비스에 걸어 둔 덮어쓰기. 이제 eden@.service 를 쓰므로 지운다.
if [[ -f /etc/systemd/system/eden.service.d/deploy.conf ]]; then
    rm /etc/systemd/system/eden.service.d/deploy.conf
    rmdir --ignore-fail-on-non-empty /etc/systemd/system/eden.service.d
fi

systemctl daemon-reload
systemctl enable --now eden-deploy.timer
echo "설치 완료. 진행 상황: journalctl -u eden-deploy -f"
