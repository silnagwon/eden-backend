#!/usr/bin/env bash
# 최신 GitHub 릴리스를 확인해, 새 버전이면 받아서 eden 서비스를 교체한다.
# eden-deploy.timer 가 1분마다 root 로 실행한다.
#
#   eden-deploy          새 버전이 있고 접속자가 없으면 배포
#   eden-deploy --now    접속자가 있어도, 전에 실패한 버전이어도 바로 배포
set -euo pipefail

RELEASES_URL=${EDEN_RELEASES_URL:-https://github.com/silnagwon/eden-backend/releases}
BASE=${EDEN_BASE:-/opt/eden}
SERVICE=${EDEN_SERVICE:-eden}
PORT=${EDEN_PORT:-7777}
START_TIMEOUT=${EDEN_START_TIMEOUT:-20} # 새 버전이 포트를 열 때까지 기다리는 시간(초)
KEEP=3                                  # 서버에 남겨 두는 버전 수

force=false
[[ ${1:-} == --now ]] && force=true

# 이전 실행이 아직 끝나지 않았으면 이번에는 넘어간다.
exec 9>"$BASE/.deploy.lock"
flock -n 9 || exit 0

# releases/latest 는 releases/tag/<태그> 로 리다이렉트된다. API 가 아니라서 호출 횟수 제한에 걸리지 않는다.
latest=$(curl -fsS --max-time 20 -o /dev/null -w '%{redirect_url}' "$RELEASES_URL/latest")
tag=${latest##*/}
# 릴리스가 하나도 없으면 releases 로 리다이렉트된다. 경로로 쓰는 값이므로 형식도 확인한다.
[[ $tag =~ ^server-[0-9]+\.[0-9]+$ ]] || { echo "배포할 릴리스가 없습니다: '$latest'"; exit 0; }

release="$BASE/releases/$tag"
current=$(readlink "$BASE/current")
[[ $current == "$release" ]] && exit 0
if ! $force && [[ -f $BASE/.failed && $(<"$BASE/.failed") == "$tag" ]]; then
    exit 0 # 이미 실패해서 되돌린 버전. 새 릴리스가 나올 때까지 다시 시도하지 않는다.
fi

if [[ ! -d $release ]]; then
    echo "$tag 내려받는 중"
    tmp=$(mktemp -d "$BASE/.download.XXXXXX")
    trap 'rm -rf "$tmp"' EXIT
    for file in eden-server.tgz eden-server.tgz.sha256; do
        curl -fsSL --retry 3 --max-time 300 -o "$tmp/$file" "$RELEASES_URL/download/$tag/$file"
    done
    (cd "$tmp" && sha256sum --check --quiet eden-server.tgz.sha256)

    mkdir "$tmp/app"
    tar -xzf "$tmp/eden-server.tgz" -C "$tmp/app" --no-same-owner
    chmod 755 "$tmp/app" "$tmp/app/eden-backend"
    mkdir -p "$BASE/releases"
    mv -T "$tmp/app" "$release"
fi

# 방 상태가 메모리에만 있어 재시작하면 진행 중인 게임이 사라진다. 접속자가 없을 때까지 미룬다.
players=$(ss -Htn state established "( sport = :$PORT )" | wc -l)
if ! $force && ((players > 0)); then
    echo "$tag 대기 중: 접속 ${players}개. 모두 나가면 배포합니다."
    exit 0
fi

switch_to() {
    ln -sfn "$1" "$BASE/.current.new" &&
        mv -T "$BASE/.current.new" "$BASE/current" || return
    # 새 버전이 반복해서 죽었으면 systemd 의 재시작 횟수 제한에 걸려 되돌리기도 거부되므로 초기화한다.
    systemctl reset-failed "$SERVICE" 2>/dev/null || true
    systemctl restart "$SERVICE"
}

# 포트를 열고, 그 뒤 3초 동안 재시작 없이 같은 프로세스로 살아 있으면 정상으로 본다.
is_healthy() {
    local pid deadline=$((SECONDS + START_TIMEOUT))
    until [[ -n $(ss -Htln "( sport = :$PORT )") ]]; do
        ((SECONDS < deadline)) || return 1
        sleep 0.5
    done
    pid=$(systemctl show -p MainPID --value "$SERVICE")
    sleep 3
    [[ $pid != 0 && $(systemctl show -p MainPID --value "$SERVICE") == "$pid" ]] &&
        [[ -n $(ss -Htln "( sport = :$PORT )") ]]
}

echo "$tag 배포 시작 (이전: $current)"
if switch_to "$release" && is_healthy; then
    rm -f "$BASE/.failed"
    echo "$tag 배포 완료"
else
    echo "$tag 실행 실패. $current 로 되돌립니다." >&2
    echo "$tag" >"$BASE/.failed"
    if ! switch_to "$current" || ! is_healthy; then
        echo "되돌린 버전도 실행되지 않습니다. journalctl -u $SERVICE 를 확인하세요." >&2
    fi
    exit 1
fi

# 오래된 버전 정리. 지금 버전과 직전 버전은 항상 남긴다.
find "$BASE/releases" -mindepth 1 -maxdepth 1 -type d -name 'server-*' -printf '%f\n' | sort -Vr | tail -n +$((KEEP + 1)) |
    while read -r old; do
        [[ $BASE/releases/$old == "$release" || $BASE/releases/$old == "$current" ]] || rm -rf "${BASE:?}/releases/$old"
    done
