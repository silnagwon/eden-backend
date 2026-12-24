#!/usr/bin/env bash
# 배포 서버에 자동 배포를 설치한다. 서버에서 한 번만 실행하면 된다. (다시 실행해도 안전하다)
# /opt/eden 에 서버가 이미 있고 eden 서비스가 등록되어 있어야 한다.
set -euo pipefail

BASE=/opt/eden
cd "$(dirname "$0")"

[[ $EUID == 0 ]] || { echo "sudo 로 실행하세요." >&2; exit 1; }
[[ -x $BASE/eden-backend || -L $BASE/current ]] || { echo "$BASE 에 서버가 없습니다." >&2; exit 1; }
systemctl cat eden >/dev/null

# 처음에는 current 가 지금 설치된 /opt/eden 자체를 가리킨다. 첫 자동 배포가 실패하면 여기로 되돌아온다.
[[ -L $BASE/current ]] || ln -s "$BASE" "$BASE/current"

install -m 755 eden-deploy.sh /usr/local/bin/eden-deploy
install -m 644 eden-deploy.service eden-deploy.timer /etc/systemd/system/

# eden 서비스가 current 링크의 실행 파일을 쓰도록 실행 경로만 덮어쓴다.
mkdir -p /etc/systemd/system/eden.service.d
cat >/etc/systemd/system/eden.service.d/deploy.conf <<EOF
[Service]
WorkingDirectory=$BASE/current
ExecStart=
ExecStart=$BASE/current/eden-backend
EOF

systemctl daemon-reload
systemctl enable --now eden-deploy.timer
echo "설치 완료. 진행 상황: journalctl -t eden-deploy -f"
