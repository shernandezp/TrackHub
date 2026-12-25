---
id: users-roles-groups
title: Users, roles, and groups
description: Add the people who sign in to your account, assign roles and policies, and organise units, staff and users into groups.
category: administration
screens: [manageAdmin]
related: [roles-and-permissions, management-overview, admin-account-setup]
tags: [users, roles, policies, groups, permissions]
order: 20
---

# Users, roles, and groups

These sections live on the [Account Management](topic:management-overview) screen, which only **Managers** can open. **Users**, **Roles**, and **Policies** sit under the **Users & Access** group; **Groups** sits under the **Fleet & Tracking** group. Pick a section in the section list to open it.

## Users

The **Users** section manages the people who can sign in to your account.

Columns: **Username** (each row shows the person's email with their username beneath), **First Name**, **Last Name**, **Status**, **Action**, and **Password**.

To add a user, press **Add**. The **User Details** dialog collects:

- **Email Address** — required.
- **Password** — required, and shown only when you are creating a new user.
- **Username** — required.
- **First Name** (required), **Second Name**, **Last Name** (required), **Second Surname**.
- **Date of Birth**.
- **Active** and **Integration User** checkboxes.

Press **Save**. A new password must meet your account's password policy (the server rejects passwords that are too weak — typically at least 8 characters with an uppercase letter, a lowercase letter, and a number).

Row actions:

- **Edit** — reopens the **User Details** dialog to change the person's details. The password field is hidden when editing.
- **Delete** — removes the user (you are asked to confirm).
- **Password** — the link in the **Password** column opens the **Update Password** dialog; type a new password and **Save**.
- **Status** — a user who is not locked shows **Active**. When a user is locked out (for example after too many failed sign-ins) the column shows an **Unlock** button; click it to unlock the account immediately.

### People who already sign in to TrackHub

One person has **one sign-in** — their e-mail address and one password — however many accounts they belong to. That is what lets a consultant or a contractor work in two accounts with the same sign-in.

- **Add by e-mail** (beside **Add**) asks for the **Email Address**, **First Name**, **Last Name** and a role, and ends on a message you copy and send to the person. The message is shown **once**: the secret in it is not stored.
  - A **new address** gets a link and a **temporary password**. The person opens the link, chooses their own password on the **Choose your password** page and then signs in. Until they do, the sign-in is refused.
  - An address that **already signs in to TrackHub** gets an **access code**, valid for 7 days. The person signs in with their usual e-mail and password, opens **Profile** and enters it under **Access to another account**. Until then the row shows **Access code pending**, with **New code** to issue another, and you can neither set a password for the person nor unlock them: the sign-in is theirs, and your account has no say over it before they accept.
  - A person who already uses your account needs nothing sent.
- Creating a user with **Add** for an address that already exists is refused; use **Add by e-mail** for it.
- **Password** — when you set a new password for someone, they must choose their own at the next sign-in. If they also use TrackHub in another account, that access is paused until that account's administrator gives them a new access code: a password you know must not open someone else's account.
- **Switch account** — a person who belongs to more than one account sees a **Switch account** button (two opposite arrows) in the top bar; it lists their accounts.
Which roles and policies a user holds are assigned in the **Roles** and **Policies** sections, not in this dialog. **A user you create here has no role until you assign one** — see [Setting up your account](topic:admin-account-setup) for what to do next, and in what order.

## Roles

Roles group permissions together. Your account's built-in roles are **Manager**, **User**, and **Administrator**.

The section lists each role with a **Roles** column and an **Action** column. Roles are not created or deleted here — you only assign users to them.

Click **Assign** on a role to open the **Assign Role** dialog:

- Pick a **User** from the dropdown to add them to the role.
- The table lists the users already in the role by **Username**; select one or more rows to remove them.
- Close the dialog when you are finished.

For what each role can do, see [Roles and permissions](topic:roles-and-permissions).

## Policies

Policies are finer-grained permission sets: **Full Access**, **Manage Users**, **Read Only**, **Limited Update**, and **Audit**. This section controls which users hold each policy.

The section lists each policy with a **Policies** column and an **Action** column. Click **Assign** to open the **Assign Policy** dialog, which works exactly like the role dialog: add a user from the dropdown, or select listed users and remove them, then close.

See [Roles and permissions](topic:roles-and-permissions) for how roles and policies combine.

## Groups

Groups let you organise units, staff and users together — for example by branch, region or department. Units and staff are assigned to groups, and groups are assigned to users.

![Groups table with Assign actions for users, units and staff](assets/en/groups.png)

Groups decide what a plain **User** sees: only the units and staff in their groups appear on their map, their trip pickers and their reports. A User in no group sees nothing. Managers and Administrators see everything in the account regardless of groups.

Columns: **Groups** (name), **Description**, **Action**, **Users**, **Units**, and **Staff**.

To add a group, press **Add**. The **Group Details** dialog asks for a **Name** (required), a **Description** (required), and an **Active** checkbox. Press **Save**.

Row actions:

- **Edit** and **Delete** in the **Action** column change or remove the group (deletion asks you to confirm).
- **Assign** in the **Users** column opens the **Assign User** dialog: add users to the group from the dropdown, or select listed users and remove them.
- **Assign** in the **Units** column opens the **Assign Unit** dialog: add units to the group from the dropdown, or select listed units and remove them.
- **Assign** in the **Staff** column opens the **Assign Staff** dialog: add staff members to the group from the dropdown, or select listed staff members and remove them. An inactive staff member cannot be added.
