#!/usr/bin/env bash
# 최신 GitHub 릴리스를 확인해, 새 버전이면 받아서 무중단으로 교체한다.
# eden-deploy.timer 가 1분마다 root 로 실행한다.
#
#   1. 새 버전을 eden@<태그> 로 띄운다. 옛 버전과 같은 포트를 함께 연다. (SO_REUSEPORT)
#   2. 새 버전이 정상이면 옛 버전을 stop 한다. 옛 버전은 새 접속을 받지 않고, 진행 중인 게임이 끝나면 종료한다.
#   3. 새 버전이 비정상이면 새 버전만 끈다. 옛 버전은 건드리지 않는다.
#
#   eden-deploy           새 버전이 있으면 배포
#   eden-deploy --force   전에 실패한 버전이어도 다시 시도하고, 옛 방식 서비스(eden)가 있으면 접속자가 있어도 옮긴다
set -euo pipefail

RELEASES_URL=${EDEN_RELEASES_URL:-https://github.com/silnagwon/eden-backend/releases}
BASE=/opt/eden
PORT=7777                                # 서버의 ServerOptions.Port 와 같아야 한다
LEGACY=eden.service                      # 무중단 배포 전의 서비스. 처음 한 번만 옮긴다.
START_TIMEOUT=${EDEN_START_TIMEOUT:-20}  # 새 버전이 포트를 열 때까지 기다리는 시간(초)
KEEP=3                                   # 서버에 남겨 두는 버전 수 (실행 중인 버전은 따로 항상 남긴다)

force=false
[[ ${1:-} == --force ]] && force=true

# 이전 실행이 아직 끝나지 않았으면 이번에는 넘어간다.
exec 9>"$BASE/.deploy.lock"
flock -n 9 || exit 0

# releases/latest 는 releases/tag/<태그> 로 리다이렉트된다. API 가 아니라서 호출 횟수 제한에 걸리지 않는다.
latest=$(curl -fsS --max-time 20 -o /dev/null -w '%{redirect_url}' "$RELEASES_URL/latest")
tag=${latest##*/}
# 릴리스가 하나도 없으면 releases 로 리다이렉트된다. 경로와 유닛 이름으로 쓰는 값이므로 형식도 확인한다.
[[ $tag =~ ^server-[0-9]+\.[0-9]+$ ]] || { echo "배포할 릴리스가 없습니다: '$latest'"; exit 0; }

unit="eden@$tag.service"
release="$BASE/releases/$tag"

# 지금 새 접속을 받고 있는 인스턴스. (정리 중인 옛 버전은 deactivating 이라 빠진다)
mapfile -t serving < <(systemctl list-units --type=service --state=active --plain --no-legend 'eden@*' | awk '{print $1}')
for u in "${serving[@]}"; do
    [[ $u == "$unit" ]] && exit 0 # 이미 최신
done
if ! $force && [[ -f $BASE/.failed && $(<"$BASE/.failed") == "$tag" ]]; then
    exit 0 # 이미 실패한 버전. 새 릴리스가 나올 때까지 다시 시도하지 않는다.
fi

fail() {
    echo "$tag 배포 실패: $1" >&2
    echo "$tag" >"$BASE/.failed"
    exit 1
}

if [[ ! -d $release ]]; then
    echo "$tag 내려받는 중"
    tmp=$(mktemp -d "$BASE/.download.XXXXXX")
    trap 'rm -rf "$tmp"' EXIT
    for file in eden-server.tgz eden-server.tgz.sha256; do
        # 네트워크 오류는 다음 실행에서 다시 시도한다. (실패로 기록하지 않음)
        curl -fsSL --retry 3 --max-time 300 -o "$tmp/$file" "$RELEASES_URL/download/$tag/$file"
    done
    # 여기부터의 실패는 릴리스 자체가 잘못된 것이라, 다시 받아도 같다.
    (cd "$tmp" && sha256sum --check --quiet eden-server.tgz.sha256) || fail "체크섬이 맞지 않습니다"
    mkdir "$tmp/app"
    tar -xzf "$tmp/eden-server.tgz" -C "$tmp/app" --no-same-owner || fail "압축을 풀 수 없습니다"
    [[ -f $tmp/app/eden-backend ]] || fail "패키지에 eden-backend 가 없습니다"
    chmod 755 "$tmp/app" "$tmp/app/eden-backend"
    mkdir -p "$BASE/releases"
    mv -T "$tmp/app" "$release"
fi

# 옛 방식 서비스는 SO_REUSEPORT 없이 포트를 열고 있어 같이 띄울 수 없다. 처음 한 번만 멈추고 옮긴다.
# 이때는 진행 중인 게임이 사라지므로 접속자가 없을 때까지 미룬다.
legacy_stopped=false
if systemctl is-active --quiet "$LEGACY"; then
    players=$(ss -Htn state established "( sport = :$PORT )" | wc -l)
    if ! $force && ((players > 0)); then
        echo "$tag 대기 중: 옛 방식 서비스에서 처음 옮기는 배포라 접속 ${players}개가 모두 나가면 진행합니다."
        exit 0
    fi
    echo "옛 방식 서비스($LEGACY)를 멈추고 옮깁니다"
    systemctl stop "$LEGACY"
    legacy_stopped=true
fi

# 새 인스턴스가 포트를 열고, 그 뒤 3초 동안 재시작 없이 같은 프로세스로 살아 있으면 정상으로 본다.
# 옛 버전도 같은 포트를 열고 있으므로, 새 인스턴스의 프로세스가 연 것인지 확인한다.
listens() { ss -Htlnp "( sport = :$PORT )" | grep -q "pid=$1,"; }
is_healthy() {
    local pid deadline=$((SECONDS + START_TIMEOUT))
    while :; do
        pid=$(systemctl show -p MainPID --value "$unit")
        [[ $pid != 0 ]] && listens "$pid" && break
        ((SECONDS < deadline)) || return 1
        sleep 0.5
    done
    sleep 3
    [[ $(systemctl show -p MainPID --value "$unit") == "$pid" ]] && listens "$pid"
}

echo "$tag 시작 (지금 버전: ${serving[*]:-없음})"
systemctl reset-failed "$unit" 2>/dev/null || true
if ! systemctl start "$unit" || ! is_healthy; then
    # 비정상인 새 버전은 정리를 기다리지 않는다. 30초 안에 안 꺼지면 강제로 끈다.
    timeout 30 systemctl stop "$unit" || systemctl kill -s KILL "$unit" || true
    if $legacy_stopped; then
        systemctl start "$LEGACY" || echo "옛 방식 서비스도 실행되지 않습니다. journalctl -u $LEGACY 를 확인하세요." >&2
    fi
    fail "실행되지 않습니다. journalctl -u $unit 를 확인하세요."
fi

# 재부팅하면 새 버전만 뜨게 한다.
systemctl enable --quiet "$unit"
for u in "${serving[@]}"; do
    systemctl disable --quiet "$u" || true
    echo "$u 정리 시작: 진행 중인 게임이 끝나면 종료됩니다"
    systemctl stop --no-block "$u"
done
if $legacy_stopped; then
    systemctl disable --quiet "$LEGACY" || true
fi
rm -f "$BASE/.failed"
echo "$tag 배포 완료"

# 오래된 버전 정리. 실행 중이거나 정리 중인 버전은 남긴다.
find "$BASE/releases" -mindepth 1 -maxdepth 1 -type d -name 'server-*' -printf '%f\n' | sort -Vr | tail -n +$((KEEP + 1)) |
    while read -r old; do
        state=$(systemctl is-active "eden@$old.service" || true)
        [[ $state == active || $state == activating || $state == deactivating ]] || rm -rf "${BASE:?}/releases/$old"
    done
