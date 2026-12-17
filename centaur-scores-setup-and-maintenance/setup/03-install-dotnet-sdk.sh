#!/bin/bash
# Installs the .NET 10 SDK from Microsoft's signed apt repository, so that
# .NET security patches arrive through apt / unattended-upgrades like every
# other package. The SDK (not just the runtime) is needed because
# update/deploy.sh builds the API locally on this server via `dotnet publish`.
#
# What this sets up:
#   - packages.microsoft.com for this Debian release (via packages-microsoft-prod.deb)
#   - an apt pin so ONLY dotnet/aspnetcore/netstandard packages come from it
#   - unattended-upgrades permission to install updates from it
#   - an apt hook that restarts the running API slot(s) when the .NET runtime
#     changes, so a patched runtime is actually used
#   - /usr/local/bin/dotnet -> /usr/bin/dotnet (the systemd units use this path)
#
# Safe to re-run.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
source ../lib/common.sh
require_root

DOTNET_PACKAGE="dotnet-sdk-10.0"
. /etc/os-release
MS_REPO_DEB_URL="https://packages.microsoft.com/config/debian/${VERSION_ID}/packages-microsoft-prod.deb"

# --- Microsoft apt repository ------------------------------------------------
if ! dpkg -s packages-microsoft-prod >/dev/null 2>&1; then
    log "adding Microsoft apt repository for Debian ${VERSION_ID}..."
    tmp_deb="$(mktemp --suffix=.deb)"
    curl -fsSL "${MS_REPO_DEB_URL}" -o "${tmp_deb}"
    dpkg -i "${tmp_deb}"
    rm -f "${tmp_deb}"
fi

# Only take .NET packages from Microsoft; everything else stays Debian's.
# The package-specific entry takes precedence over the catch-all below it.
cat > /etc/apt/preferences.d/microsoft-dotnet <<'EOF'
# Managed by centaur-scores-setup-and-maintenance (setup/03-install-dotnet-sdk.sh).
Package: dotnet* aspnetcore* netstandard*
Pin: origin packages.microsoft.com
Pin-Priority: 500

Package: *
Pin: origin packages.microsoft.com
Pin-Priority: 1
EOF

# Let unattended-upgrades install .NET patches from Microsoft's repository.
cat > /etc/apt/apt.conf.d/52unattended-upgrades-microsoft <<'EOF'
// Managed by centaur-scores-setup-and-maintenance (setup/03-install-dotnet-sdk.sh).
Unattended-Upgrade::Origins-Pattern {
        "site=packages.microsoft.com";
};
EOF

# --- restart the API when the .NET runtime changes ----------------------------
cat > /usr/local/sbin/centaur-scores-dotnet-restart <<'EOF'
#!/bin/sh
# Managed by centaur-scores-setup-and-maintenance (setup/03-install-dotnet-sdk.sh).
# Called by apt after every dpkg run. If the set of installed .NET runtimes
# changed, restart the running API slot(s) so they pick up the new runtime.
# Must never fail: a non-zero exit would make apt report an error.
STATE_DIR=/var/lib/centaur-scores-dotnet
STATE_FILE="${STATE_DIR}/runtimes"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

new="$(/usr/bin/dotnet --list-runtimes 2>/dev/null)" || exit 0
[ -n "${new}" ] || exit 0
old="$(cat "${STATE_FILE}" 2>/dev/null)"
[ "${new}" = "${old}" ] && exit 0

mkdir -p "${STATE_DIR}"
printf '%s\n' "${new}" > "${STATE_FILE}"
# First run only records the current state.
[ -z "${old}" ] && exit 0

for unit in $(systemctl list-units --state=active --no-legend --plain 'centaur-scores-api-*.service' | awk '{print $1}'); do
    logger -t centaur-scores-dotnet-restart ".NET runtime changed, restarting ${unit}"
    systemctl try-restart "${unit}" || logger -t centaur-scores-dotnet-restart "WARNING: restart of ${unit} failed"
done
exit 0
EOF
chmod 755 /usr/local/sbin/centaur-scores-dotnet-restart

cat > /etc/apt/apt.conf.d/99centaur-scores-dotnet-restart <<'EOF'
// Managed by centaur-scores-setup-and-maintenance (setup/03-install-dotnet-sdk.sh).
DPkg::Post-Invoke { "if [ -x /usr/local/sbin/centaur-scores-dotnet-restart ]; then /usr/local/sbin/centaur-scores-dotnet-restart || true; fi"; };
EOF

# --- install the SDK ----------------------------------------------------------
log "installing ${DOTNET_PACKAGE} from Microsoft's apt repository..."
apt-get update
DEBIAN_FRONTEND=noninteractive apt-get install -y "${DOTNET_PACKAGE}"

[[ -x /usr/bin/dotnet ]] || die "/usr/bin/dotnet not found after installing ${DOTNET_PACKAGE}"
/usr/bin/dotnet --list-runtimes | grep -q '^Microsoft.AspNetCore.App 10\.' \
    || die "ASP.NET Core 10 runtime missing after installing ${DOTNET_PACKAGE}"

ln -sfn /usr/bin/dotnet /usr/local/bin/dotnet
# Record the current runtimes so the apt hook only reacts to later changes.
/usr/local/sbin/centaur-scores-dotnet-restart

log "installed: SDK $(dotnet --version)"
log "03-install-dotnet-sdk.sh done."
