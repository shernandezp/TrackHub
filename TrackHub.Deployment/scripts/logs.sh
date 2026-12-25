#!/bin/bash
# =============================================================================
# TrackHub Log Viewer Script
# =============================================================================
# View logs from services
# Usage: ./logs.sh [service_name] [options]
# =============================================================================

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(dirname "$SCRIPT_DIR")"

cd "$PROJECT_DIR"
COMPOSE_FILE="docker-compose.yml"

compose_services() {
    docker compose -f "$COMPOSE_FILE" config --services 2>/dev/null | sort
}

usage() {
    echo "Usage: $0 [service_name] [options]"
    echo ""
    # The names come from Compose, so a new service needs no edit here.
    echo "Services (default: all):"
    compose_services | sed 's/^/  /'
    echo ""
    echo "Options:"
    echo "  -f, --follow  - Follow log output (default)"
    echo "  -n, --lines   - Number of lines to show (default: 100)"
    echo "  --no-follow   - Don't follow, just show last lines"
    echo ""
    echo "Examples:"
    echo "  $0                    # All services, follow mode"
    echo "  $0 manager            # Manager service, follow mode"
    echo "  $0 security -n 50     # Security service, last 50 lines, follow"
    echo "  $0 nginx --no-follow  # Nginx, last 100 lines, no follow"
}

SERVICE="all"
FOLLOW="-f"
LINES="100"

# Parse arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        -f|--follow)
            FOLLOW="-f"
            shift
            ;;
        --no-follow)
            FOLLOW=""
            shift
            ;;
        -n|--lines)
            LINES="$2"
            shift 2
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            if [ "$1" != "all" ] && ! compose_services | grep -qxF -- "$1"; then
                echo "Unknown option or service: $1"
                usage
                exit 1
            fi
            SERVICE="$1"
            shift
            ;;
    esac
done

if [ "$SERVICE" == "all" ]; then
    docker compose -f "$COMPOSE_FILE" logs --tail="$LINES" $FOLLOW
else
    docker compose -f "$COMPOSE_FILE" logs --tail="$LINES" $FOLLOW "$SERVICE"
fi
