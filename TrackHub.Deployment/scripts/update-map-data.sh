#!/bin/bash
# update-map-data.sh  rebuild the map data this deployment uses from fresh downloads
# The road data goes first, as on a deploy: the street in an address comes from it. Each set is built aside
# and swapped in, so a failed one keeps its current data; the exit code is 1 when any failed.

dir=$(dirname "$0")
geocoding=${LOCAL_GEOCODING:-false}
failed=0

if [ "$geocoding" != true ] && [ "${ROUTING_PROVIDER:-}" != Local ]; then
    echo "This deployment uses neither the local geocoder nor the built-in router; there is no map data to update."
    exit 0
fi

"$dir/import-roads.sh" --refresh || failed=1
if [ "$geocoding" = true ]; then
    "$dir/import-geocoding.sh" --refresh || failed=1
fi

exit $failed
