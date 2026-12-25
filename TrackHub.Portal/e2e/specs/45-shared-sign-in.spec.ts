import { test, expect, uniqueEmail } from '../fixtures';
import { loginForm, signIn } from '../fixtures/auth';

const ROLES = 'query { roles { roleId name } }';
const ADD_USER =
  'mutation($command: AddUserCommandInput!) { addUser(command: $command) { userId temporaryPassword accessCode } }';
const DELETE_USER = 'mutation($id: UUID!) { deleteUser(id: $id) }';
const NEW_PASSWORD = 'E2eChosen9pass';

interface Added {
  addUser: { userId: string; temporaryPassword: string | null; accessCode: string | null };
}

test.describe('one sign-in for a person', () => {
  test('a new person chooses their password before the first sign-in', async ({ api, anonPage, cleanup, t }) => {
    const email = uniqueEmail('first');
    const roles = await api.gql<{ roles: { roleId: number; name: string }[] }>('security', ROLES);
    const { addUser } = await api.gql<Added>('security', ADD_USER, {
      command: { emailAddress: email, firstName: 'E2E', lastName: 'First', roleId: roles.roles.find((role) => role.name === 'User')!.roleId },
    });
    cleanup.add(`user ${email}`, async () => {
      await api.gql('security', DELETE_USER, { id: addUser.userId });
    });
    expect(addUser.temporaryPassword).toBeTruthy();

    const form = loginForm(anonPage);
    await anonPage.goto('/dashboard');
    await expect(form.email).toBeVisible({ timeout: 60_000 });
    await form.email.fill(email);
    await form.password.fill(addUser.temporaryPassword!);
    await form.submit.click();
    await expect(form.error).toBeVisible();

    await anonPage.goto(`/account/password?email=${encodeURIComponent(email)}`);
    await expect(anonPage.locator('#emailAddress')).toHaveValue(email);
    await anonPage.locator('#temporaryPassword').fill(addUser.temporaryPassword!);
    await anonPage.locator('#newPassword').fill(NEW_PASSWORD);
    await anonPage.locator('#confirmPassword').fill(NEW_PASSWORD);
    await anonPage.getByRole('button', { name: t('firstPassword.submit') }).click();
    await expect(anonPage.getByTestId('first-password-done')).toBeVisible();

    const signedIn = await signIn(anonPage, { email, password: NEW_PASSWORD });
    expect(signedIn.error ?? '').toBe('');
  });
});
