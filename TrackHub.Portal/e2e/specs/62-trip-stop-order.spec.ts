import { test, expect, unique } from '../fixtures';
import { planTrip, plannerStop, releaseAfterwards } from '../pages/trips';

// Three stops are added north, south and north again of the planned trip, so a shorter order always exists.
const ZIGZAG = [
  { latitude: 4.76, longitude: -74.04 },
  { latitude: 4.58, longitude: -74.08 },
  { latitude: 4.755, longitude: -74.045 },
];

test.describe('trip stop order', () => {
  test('a dispatcher takes the suggested stop order and gets a newly planned route', async ({
    shell,
    page,
    t,
    api,
    cleanup,
  }) => {
    const routing = await api.tryGql<{ tripRoutingCapabilities: { stopOrderSuggestion: boolean } }>(
      'tripManagement',
      'query { tripRoutingCapabilities { stopOrderSuggestion } }'
    );
    test.skip(
      !routing?.tripRoutingCapabilities.stopOrderSuggestion,
      "This deployment's routing provider does not suggest a stop order (it needs ROUTING_PROVIDER=Local)."
    );

    const code = `e2e-trip-${unique()}`;
    await shell.open('tripManager');
    releaseAfterwards(api, cleanup, code);
    await planTrip(page, t, code);
    await expect(plannerStop(page, 1)).toBeVisible({ timeout: 60_000 });

    const found = await api.gql<{ trips: { items: { tripId: string; code: string }[] } }>(
      'tripManagement',
      'query($search: String) { trips(query: { search: $search, take: 50 }) { items { tripId code } } }',
      { search: code }
    );
    const tripId = found.trips.items.find((row) => row.code === code)!.tripId;
    const names = ZIGZAG.map((_, index) => `e2e-order-${index + 1}-${unique()}`);
    for (const [index, point] of ZIGZAG.entries()) {
      await api.gql(
        'tripManagement',
        'mutation($tripId: UUID!, $s: TripStopDtoInput!) { addTripStop(command: { tripId: $tripId, stop: $s }) { tripStopId } }',
        { tripId, s: { name: names[index], ...point, arrivalRadiusMeters: 150, requiresPod: false, priority: 1 } }
      );
    }
    // The workspace polls the trip, so the stops added through the API appear on their own.
    await expect(plannerStop(page, 4)).toContainText(names[2], { timeout: 90_000 });
    await expect(plannerStop(page, 2)).toContainText(names[0]);

    await page.getByRole('button', { name: t('tripStops.suggest.action') }).click();
    const dialog = page.getByTestId('dialog-stop-order');
    await expect(dialog.getByText(t('tripStops.suggest.suggested'), { exact: false })).toBeVisible({ timeout: 60_000 });
    await expect(dialog.getByTestId('suggested-stop-4')).toContainText(names[2]);
    await dialog.getByRole('button', { name: t('tripStops.suggest.apply') }).click();
    await expect(dialog).toBeHidden({ timeout: 90_000 });

    // The last stop stayed last, the first added stop no longer comes second, and the route was planned again.
    await expect(plannerStop(page, 4)).toContainText(names[2], { timeout: 60_000 });
    await expect(plannerStop(page, 2)).not.toContainText(names[0]);
    await expect(page.getByText(t('trips.routePlan.plannedDistance'), { exact: false })).toBeVisible({ timeout: 60_000 });
    await expect(page.getByTestId('route-attribution')).toBeVisible();
  });
});
