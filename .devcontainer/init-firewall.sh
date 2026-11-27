#!/bin/bash
set -euo pipefail  # Exit on error, undefined vars, and pipeline failures
IFS=$'\n\t'       # Stricter word splitting

# 1. Extract Docker DNS info BEFORE any flushing
DOCKER_DNS_RULES=$(iptables-save -t nat | grep "127\.0\.0\.11" || true)

# Flush existing rules and delete existing ipsets
iptables -F
iptables -X
iptables -t nat -F
iptables -t nat -X
iptables -t mangle -F
iptables -t mangle -X
ipset destroy allowed-domains 2>/dev/null || true

# 2. Selectively restore ONLY internal Docker DNS resolution
if [ -n "$DOCKER_DNS_RULES" ]; then
    echo "Restoring Docker DNS rules..."
    iptables -t nat -N DOCKER_OUTPUT 2>/dev/null || true
    iptables -t nat -N DOCKER_POSTROUTING 2>/dev/null || true
    echo "$DOCKER_DNS_RULES" | xargs -L 1 iptables -t nat
else
    echo "No Docker DNS rules to restore"
fi

# First allow DNS and localhost before any restrictions
# Every DNS query except those from root (this script, Docker's embedded DNS server)
# and nobody (dnsmasq) goes to dnsmasq, which resolves only the allowlisted domains,
# so DNS cannot carry data to any other domain.
resolvers=$(awk '$1 == "nameserver" && $2 ~ /^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$/ {print $2}' /etc/resolv.conf)
if [ -z "$resolvers" ]; then
    echo "ERROR: No IPv4 nameserver in /etc/resolv.conf"
    exit 1
fi
iptables -t nat -N DNS_ALLOWLIST
iptables -t nat -A DNS_ALLOWLIST -m owner --uid-owner root -j RETURN
iptables -t nat -A DNS_ALLOWLIST -m owner --uid-owner nobody -j RETURN
iptables -t nat -A DNS_ALLOWLIST -j REDIRECT --to-ports 53
for proto in udp tcp; do
    # Insert first, so queries to 127.0.0.11 reach dnsmasq before Docker's DNS rules.
    iptables -t nat -I OUTPUT 1 -p "$proto" --dport 53 -j DNS_ALLOWLIST
    iptables -A OUTPUT -p "$proto" --dport 53 -m owner --uid-owner root -j ACCEPT
    iptables -A OUTPUT -p "$proto" --dport 53 -m owner --uid-owner nobody -j ACCEPT
done
# Allow localhost
iptables -A INPUT -i lo -j ACCEPT
iptables -A OUTPUT -o lo -j ACCEPT

# Create ipset with CIDR support
ipset create allowed-domains hash:net

# Fetch GitHub meta information and aggregate + add their IP ranges
echo "Fetching GitHub IP ranges..."
gh_ranges=$(curl -s https://api.github.com/meta)
if [ -z "$gh_ranges" ]; then
    echo "ERROR: Failed to fetch GitHub IP ranges"
    exit 1
fi

if ! echo "$gh_ranges" | jq -e '.web and .api and .git' >/dev/null; then
    echo "ERROR: GitHub API response missing required fields"
    exit 1
fi

echo "Processing GitHub IPs..."
while read -r cidr; do
    if [[ ! "$cidr" =~ ^[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,3}/[0-9]{1,2}$ ]]; then
        echo "ERROR: Invalid CIDR range from GitHub meta: $cidr"
        exit 1
    fi
    echo "Adding GitHub range $cidr"
    ipset add allowed-domains "$cidr"
done < <(echo "$gh_ranges" | jq -r '(.web + .api + .git)[]' | aggregate -q)

# Required hosts abort the script on any failure. Optional hosts only warn and
# skip, so a flaky non-essential host cannot abort the firewall and kill all
# networking.
REQUIRED_DOMAINS=(
    "api.anthropic.com"
    "claude.ai"
    "platform.claude.com"
)
OPTIONAL_DOMAINS=(
    "downloads.claude.ai"           # Native updater: version check, manifest, binary.
    "mcp-proxy.anthropic.com"       # claude.ai connectors.
    "marketplace.visualstudio.com"  # VS Code server: extension install and update.
    "vscode.blob.core.windows.net"
    "update.code.visualstudio.com"
    # GitHub downloads, listed by name because the meta ranges do not cover codeload.
    "codeload.github.com"
    "raw.githubusercontent.com"
    "objects.githubusercontent.com"
    "release-assets.githubusercontent.com"
    "api.nuget.org"                 # `dotnet restore` for packages the image did not pre-restore.
)

allow_domain() {
    local domain=$1 mode=$2 ips ip
    echo "Resolving $domain..."
    ips=$(dig +noall +answer A "$domain" | awk '$4 == "A" {print $5}') || true
    if [ -z "$ips" ]; then
        if [ "$mode" = required ]; then
            echo "ERROR: Failed to resolve $domain"
            exit 1
        fi
        echo "WARNING: Failed to resolve $domain - skipping"
        return 0
    fi
    while read -r ip; do
        if [[ ! "$ip" =~ ^[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,3}$ ]]; then
            if [ "$mode" = required ]; then
                echo "ERROR: Invalid IP from DNS for $domain: $ip"
                exit 1
            fi
            echo "WARNING: Invalid IP from DNS for $domain: $ip - skipping"
            continue
        fi
        echo "Adding $ip for $domain"
        ipset add allowed-domains "$ip" -exist
    done <<< "$ips"
}

for domain in "${REQUIRED_DOMAINS[@]}"; do allow_domain "$domain" required; done
for domain in "${OPTIONAL_DOMAINS[@]}"; do allow_domain "$domain" optional; done

dns_servers=()
for domain in "${REQUIRED_DOMAINS[@]}" "${OPTIONAL_DOMAINS[@]}" github.com githubusercontent.com; do
    while read -r ns; do dns_servers+=("--server=/$domain/$ns"); done <<< "$resolvers"
done
pkill -x dnsmasq || true
while pgrep -x dnsmasq >/dev/null; do sleep 0.1; done
dnsmasq --conf-file=/dev/null --user=nobody --group=nogroup --listen-address=127.0.0.1 \
    --bind-interfaces --no-resolv "${dns_servers[@]}" --address=/#/

# Get host IP from default route
HOST_IP=$(ip route | grep default | cut -d" " -f3)
if [ -z "$HOST_IP" ]; then
    echo "ERROR: Failed to detect host IP"
    exit 1
fi

HOST_NETWORK=$(echo "$HOST_IP" | sed "s/\.[0-9]*$/.0\/24/")
echo "Host network detected as: $HOST_NETWORK"

# Set up remaining iptables rules
iptables -A INPUT -s "$HOST_NETWORK" -j ACCEPT
iptables -A OUTPUT -d "$HOST_NETWORK" -j ACCEPT

# Set default policies to DROP first
iptables -P INPUT DROP
iptables -P FORWARD DROP
iptables -P OUTPUT DROP

# First allow established connections for already approved traffic
iptables -A INPUT -m state --state ESTABLISHED,RELATED -j ACCEPT
iptables -A OUTPUT -m state --state ESTABLISHED,RELATED -j ACCEPT

# Then allow only specific outbound traffic to allowed domains
iptables -A OUTPUT -m set --match-set allowed-domains dst -j ACCEPT

# Explicitly REJECT all other outbound traffic for immediate feedback
iptables -A OUTPUT -j REJECT --reject-with icmp-admin-prohibited

# iptables filters IPv4 only, so IPv6 would bypass the allowlist. A kernel without
# IPv6 has no /proc/net/if_inet6, and ip6tables fails there.
if [ -e /proc/net/if_inet6 ]; then
    ip6tables -F
    ip6tables -X
    ip6tables -A INPUT -i lo -j ACCEPT
    ip6tables -A OUTPUT -o lo -j ACCEPT
    ip6tables -P INPUT DROP
    ip6tables -P FORWARD DROP
    ip6tables -P OUTPUT DROP
    ip6tables -A OUTPUT -j REJECT --reject-with icmp6-adm-prohibited
fi

echo "Firewall configuration complete"
echo "Verifying firewall rules..."
if curl --connect-timeout 5 https://example.com >/dev/null 2>&1; then
    echo "ERROR: Firewall verification failed - was able to reach https://example.com"
    exit 1
else
    echo "Firewall verification passed - unable to reach https://example.com as expected"
fi

if runuser -u node -- dig +short +time=3 +tries=1 example.com | grep -q .; then
    echo "ERROR: Firewall verification failed - DNS resolved example.com"
    exit 1
fi

# Run as node: root DNS skips dnsmasq, so only a non-root check tests the real path.
if ! runuser -u node -- curl --connect-timeout 5 https://api.github.com/zen >/dev/null 2>&1; then
    echo "ERROR: Firewall verification failed - unable to reach https://api.github.com"
    exit 1
else
    echo "Firewall verification passed - able to reach https://api.github.com as expected"
fi
