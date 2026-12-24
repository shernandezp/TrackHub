import { test, expect } from '../fixtures';
import { Section } from '../pages/tableAccordion';

test.describe('toll stations from the map', () => {
  test('an administrator loads the toll plazas of the road data, and a second load adds nothing', async ({
    page,
    shell,
    t,
    api,
  }) => {
    const routing = await api.tryGql<{ tripRoutingCapabilities: { provider: string } }>(
      'tripManagement',
      'query { tripRoutingCapabilities { provider } }'
    );
    test.skip(
      routing?.tripRoutingCapabilities.provider !== 'Local',
      'This deployment has no road data to read toll plazas from (it needs ROUTING_PROVIDER=Local).'
    );

    const catalog = new Section(page, 'toll-catalog', t);
    await shell.open('systemAdmin');
    await catalog.expand();

    const load = async () => {
      await catalog.root.getByRole('button', { name: t('tolls.catalog.loadFromMap') }).click();
      await expect(page.getByTestId('dialog-confirm').getByText(t('tolls.catalog.loadFromMapMessage'))).toBeVisible();
      await page.getByTestId('dialog-confirm').getByRole('button', { name: t('generic.confirm') }).click();
      const result = page.getByTestId('dialog-message');
      await expect(result).toBeVisible({ timeout: 120_000 });
      return result;
    };

    const first = await load();
    await first.getByRole('button', { name: t('generic.close') }).click();

    const second = await load();
    await expect(second.getByText(t('tolls.catalog.loadFromMapNone'))).toBeVisible();
    await second.getByRole('button', { name: t('generic.close') }).click();
  });
});
