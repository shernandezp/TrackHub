---
id: system-administration
title: System Administration
description: Platform-wide controls for super administrators — accounts, API clients, permissions, roles, unit types, geocoding, account features, and support access.
category: administration
screens: [systemAdmin]
related: [roles-and-permissions, gps-integration, platform-status, admin-platform-setup, feature-catalog]
tags: [admin, accounts, clients, features, roles, policies, support]
order: 70
---

# System Administration

The **System Admin** screen holds the sections that operate across the whole platform rather than one account. Pick a section in the section list on the left to open it; sections that create records show an **Add** button. Only platform Administrators can open this screen — see [Roles and permissions](topic:roles-and-permissions). Sections are described in the order they appear.

## Account

The master list of every account on the platform. Each row shows the account **Name**, **Status** (a coloured badge), and its modified time, with an **Edit**, a **Change Status**, and an **Add User** action.

Press **Add** to open the **Account Details** dialog and create an account. It collects:

- **Name** (required), **Description**, and **Time zone** — every date TrackHub works out for the account is read in this zone.
- The first user for the account: **Email Address** (required), **Password** (required), **First Name** (required), **Last Name** (required). These fields appear only when creating a new account.
- **Type** (required) and an **Active** checkbox.

Press **Save**. Creating an account also creates its first user from those fields, **with the Manager role** — that person administers their own account but has no platform-wide access. Use **Edit** on a row to change an existing account's name, description, time zone, type, or active flag (the user fields are hidden when editing).

The **Active** checkbox decides the new account's starting status: ticked creates an **Active** account, unticked creates a **Suspended** one. **Trial** cannot be chosen here.

For the whole onboarding sequence — creating an account, setting its status, and switching on its features — see [Initial platform setup](topic:admin-platform-setup).

### Changing an account's status

Accounts move through a lifecycle shown as a coloured badge in the **Status** column: **Trial**, **Active**, **Suspended**, **Cancelled**, and **Archived**.

Click **Change Status** on a row to open the dialog. The **New Status** dropdown offers only the transitions allowed from the current state:

- From **Trial** to Active, Suspended, or Cancelled
- From **Active** to Suspended or Cancelled
- From **Suspended** to Active, Cancelled, or Archived
- From **Cancelled** to Active or Archived
- **Archived** is final — no transitions are offered.

Enter a **Reason** and press **Save**. A reason is **required** when moving an account to **Suspended** or **Cancelled**; for other transitions it is optional. Suspending or cancelling an account immediately stops its users from using the app (they see an "Account Not Available" screen — see [Troubleshooting](topic:troubleshooting)).

### Adding a user to an account

Each account row has an **Add User** action. Click it to open the user dialog pre-linked to that account, fill in the user's details, and **Save** — without leaving System Administration.

## API Clients

Integration clients that let external systems connect to the platform, optionally acting as a linked user. Press **Add** to open the **API Client Details** dialog. For a new client it collects:

- **Name** (required), **Description**, and **Secret** (required) — the client's credential.
- **Linked User** — optionally tie the client to an existing user (an integration user).

Press **Save**. When editing an existing client, only the linked-user selection can be changed; name, description, and secret are set at creation. **Delete** removes a client after you confirm.

## Service Client Permissions

Fine-grained rules that say which client may perform which action on which resource, optionally scoped to one account. Press **Add** to open the **Service Client Permission** dialog. It collects **Client**, **Resource**, **Action**, **Scope**, and **Audience** (all required, entered as identifiers/text), an optional **Account** (leave blank for all accounts), an **Active** flag, and an optional **Effective From** / **Effective To** window. Use **Edit** to change a rule, or the delete action to remove it (you are asked to confirm).

## Unit Types

The categories of tracked units and the movement thresholds used to interpret their data. The catalogue of unit types is fixed — you cannot add or delete types here, only **Edit** the thresholds of an existing one. Click **Edit** on a row to open the **Unit Type Details** dialog, which collects:

- **Stopped Gap (Minutes)** (required) — how long a unit must stand still, or stay within about 100 m of the same spot, before the halt counts as a stop. Shorter halts (a traffic light) stay inside the trip.
- **Max Time Gap (Minutes)** (required) — how long a moving unit may go without reporting before the stretch is shown as **No data**. Silence while parked is simply a longer stop.
- **Max Distance (Km)** (required) — a jump between two consecutive positions larger than this is shown as **No data**.
- **ACC Based** — whether stop/move is decided from the ignition (ACC) signal. A device that reports no ignition is grouped by speed instead.
- **Online Window (Minutes)** (required) — how long after its last position a unit still counts as online. It also applies to ACC-based units while the ignition is off; parked trackers often report only once an hour, so keep it above that.
- **Online Window with Ignition On (Minutes)** (ACC Based only) — the shorter window used while the last position reported the ignition on, since a running engine reports often.

On accounts synchronized in the background, a window is never shorter than two synchronization intervals: a position only reaches TrackHub at the next poll. When a GPS provider limits how often it can be polled, its limit counts as the interval if it is longer.

## Geocoding Providers

The services used to turn coordinates into street addresses; only one provider is active at a time. Press **Add** to open the **Geocoding Provider Details** dialog:

- **Name** (required).
- **Type** (required) — **Nominatim**, **OpenRouteService**, **Google**, or **Local (built-in)**. Local needs no Endpoint URI or API key, but it only covers the regions loaded into your installation.
- **Endpoint URI** (required) and an optional **API Key**.
- **Requests per Second** (default 1) and **Timeout (Seconds)** (default 5).
- **Configuration (JSON)** — optional advanced settings.

Row actions let you **Edit** a provider, **Delete** it, or **Activate** one that is not currently active (which deactivates the previous one).

Only one provider is active platform-wide, and it is used both ways: turning a coordinate into a street address, and finding a place from a typed address. That search (**Find by address**) appears when creating a point of interest or a trip stop, and looks in the account's country first. With the local provider, or with no active provider, the search says it is not available and the point is picked on the map. **OpenRouteService** requires an API key; Nominatim does not. Route planning for [Trips](topic:trip-management) uses its own separate routing credentials and is unaffected by which provider you activate here.

## Toll Catalog

Platform-wide reference data for the toll estimates shown on the [Trips](topic:trip-management) screen. It belongs to the platform rather than to any one account: an account administrator can read the resulting estimates but cannot change tariffs.

TrackHub ships this catalog **empty on purpose**. There is no bundled national tariff feed, so an operator enters the classes, stations and tariffs their own routes actually cross. Until you do, trips report *No stations* and no estimate — never a fabricated figure and never an error.

The section has three parts.

### Vehicle classes

The tariff bands your prices are quoted in — for example a two-axle truck versus a six-axle articulated one. Each class has a **Code** (required, the value stored on trips and tariffs), a **Name** (required), an optional **Description**, and a **Order** that controls where it appears in pickers.

Classes are **deactivated**, never deleted: existing tariffs and past trip estimates keep referring to them, so removing a class outright would make historical estimates unreadable. A deactivated class stops being offered on new trips.

### Toll stations

One row per physical toll plaza. The **Toll Station Details** dialog collects:

- **Name** (required) and an optional **Code**.
- **Latitude** and **Longitude** (required). Press **Pick on map** to click the position on a map, or type the coordinates directly — both paths fill the same two fields.
- **Country**, **Region**, **Road**, **Direction**, **Operator** and **Notes** — all optional, and used to tell nearby plazas apart in the breakdown a dispatcher sees.

Stations are matched against a planned route by proximity, so the coordinates need to be on the right side of a divided road for the direction you intend. Stations are **deactivated** rather than deleted; a deactivated station stops matching new routes but stays attached to the trips that already crossed it.

Click the **Tariffs** action on a station row to load its tariffs into the panel beside the list.

### Tariffs

Prices are **effective-dated**, one row per vehicle class per date range:

- **Vehicle class** (required) — chosen from the active classes.
- **Amount** and **Currency** (required).
- **Effective from** (required) and **Effective to**. Leave the end date empty for the price that is currently in force.

This is why a price change is entered as a **new row** with a new start date rather than an edit of the old one: closing the previous window and opening a new one keeps a trip planned last quarter reproducible at last quarter's price. The tariff panel lists every window, newest first, including superseded ones.

Two windows for the same station and class may not overlap; attempting it is rejected. If a route crosses a station that has no tariff covering the trip's class and date, the trip's estimate is reported as **Partial** and lists the unpriced stations, so the gap is visible rather than silently counted as zero.

### CSV import

**Import CSV** takes a file — or pasted text — with one row per station tariff, for populating the catalog in bulk.

The import never fails as a batch. Valid rows are applied and the result panel reports how many rows were read, how many stations were created and updated, and how many tariffs were created. Rows that could not be applied are listed individually with their **row number**, an error **code** and a **message**, so you can correct just those lines and re-import. Re-importing a station that already exists updates it rather than duplicating it.

### Loading stations from the map

**Load stations from the map** adds the toll plazas found in the platform's road data as stations, each named after the plaza or the road it stands on. It adds stations only: no existing station is changed, a plaza already in the catalog is skipped, and pressing it again adds nothing new. The stations arrive without prices, so enter their tariffs before they count in a toll estimate.

## Roles

Roles bundle permissions that are then assigned to users. This section opens a permission matrix: pick a **Role** from the dropdown, then a grid of **Resources** (rows) and **Actions** (columns — Read, Edit, Export, Execute, Write, Delete, Custom). Tick a checkbox to grant that action on that resource for the role, or untick it to revoke. Each change is saved as you make it.

## Policies

Policies work the same way as roles but define reusable permission sets that can be attached elsewhere. Pick a **Policy** from the dropdown, then tick or untick the **Resource** by **Action** checkboxes to grant or revoke each permission. Changes save per checkbox.

## Account Features

Turn optional features on or off per account and set their tier and storage settings. This is the master control; managers can only view their own account's features in Account Management.

![Trip Management feature settings for an account](assets/en/system-account-features.png)

Pick an **Account** from the dropdown at the top of the section; the list then shows that account's features with **Feature**, **Enabled** (Yes/No badge), **Tier**, and **Source**, plus an **Edit** action. Press **Add** (**Add Feature to Account**) to choose an **Account** (the filtered one is preselected) and a **Feature**, then set the options. Editing an existing row fixes the account and feature and lets you change:

- **Enabled** — the on/off switch for that feature on that account.
- **Tier** — a record-keeping label (defaults to **Default**).
- The feature's settings, where it has any: **Storing Interval (Seconds)** for GPS Integration (default 360), **Retention Days** for GPS Position History (default 30), **Block assignment when the staff member's license is expired** for Workforce (default off), and the automatic trip settings for Trip Management (see the [Feature catalogue](topic:feature-catalog#trip-management)).

There are exactly eleven manageable features: GPS integration, GPS position history, geofencing, trip management, staff mobile, public links, documents, notifications, email notifications, WhatsApp notifications, and workforce. When a feature is disabled for an account, the related menu items, sections, buttons, delivery channels, and reports are hidden from its users, and anything that still gets through is refused with a "feature not enabled" message (see [Troubleshooting](topic:troubleshooting)). Disabling a feature never deletes data.

What each feature actually turns on and off — key by key, including which reports and sections disappear — is set out in the [Feature catalogue](topic:feature-catalog).

## Support Grants

Time-boxed grants that let a support user access a specific account for troubleshooting, each with a reason and a ticket reference for accountability. The list shows the **Account**, **Support User Id**, **Reason**, **Ticket Reference**, **Access Level**, the start/end window, **Status**, and actions.

Press **Add** (**Support Grant Request**) to open the dialog, which collects **Account** (required), **Support User Id** (required), **Reason** (required), **Ticket Reference** (required), **Access Level** (defaults to `read`), and **Starts At** / **Ends At** (both required). Press **Save**.

Row actions are **Approve Support Grant** (shown while the request is neither approved nor revoked) and **Revoke Support Grant** (shown until the grant is revoked). The grant status reads as requested, approved, or revoked accordingly.
