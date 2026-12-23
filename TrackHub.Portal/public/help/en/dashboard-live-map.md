---
id: dashboard-live-map
title: Live map
description: Watch your fleet in real time — fleet summary, filters, map markers, overlays, follow mode, and the units side list.
category: operation
screens: [dashboard]
related: [dashboard-trips-replay, geofences, glossary]
tags: [map, units, follow, filters]
order: 10
---

# Live map

Watch your whole fleet in real time: where every unit is right now, which ones are moving, and which are sitting inside a geofence.

Open **Dashboard** from the left-hand menu. The screen has two tabs at the top:

- **Units** — the live map with every unit and its current position (this page).
- **Positions** — historical trips and replay, covered in [Trips and replay](topic:dashboard-trips-replay).

You are on the **Units** tab by default.

Which map you see (Google or OpenStreetMap) depends on your account. TrackHub can be configured to use either provider; if your account uses Google, a Maps Key is set for you. This is an account-level setting managed by your administrator, so the map may look different from another company's TrackHub. Everything described below works the same on both.

At the top right of the screen is a **Search** box. Type a unit name or plate to narrow the [units side list](#the-units-side-list) instantly. This box appears only on the **Units** tab.

## The fleet summary

A summary strip sits across the top and always reflects your **whole** authorised fleet — the filters beside it do not change these numbers:

| Figure | What it counts |
|---|---|
| **Total Units** | Every unit reporting a position. |
| **Active Units** | Units that are online: their last position is within their unit type's online window. |
| **Moving Units** | Units currently in motion (speed greater than zero). |
| **In Geofence** | Units currently located inside one of your geofences (shown only when geofencing is switched on for your account). |
| **Critical Alerts** | Open critical-severity alerts that have not yet been acknowledged or resolved. |

**Active Units**, **Moving Units**, and **In Geofence** also show that count as a percentage of your total.

## The filter bar

Beside the summary is a row of filters that narrow **what the map shows**. They do not change the summary or the side list. Each filter is a dropdown that starts on its "all" value:

- **Group** — show only units in a chosen group (*All groups* by default).
- **Unit Type** — show only one type of unit, for example Truck or Car (*All types* by default).
- **GPS connection** — show only units served by a chosen GPS connection (*All GPS connections* by default).
- **Status** — *All statuses*, **Moving**, **Stopped**, or **Offline**.

The overlay chips — **Geofences** (when geofencing is on), **Points of Interest**, **Follow**, and **Trail** — sit on the map itself, at its top-left corner (explained in [Map overlays](#map-overlays) and [Follow mode](#follow-mode)).

## The live map

Each unit appears as a coloured badge with its name underneath. The shape and colour show the unit's status: a green teardrop pointing in the direction of travel for moving, an amber rounded square for stopped, and a grey disc with a bar for offline. A unit counts as offline when its last position is older than its unit type's online window (a shorter window applies while an ignition-based unit reports the ignition on); otherwise it is moving when its speed is above zero or its ignition is on, and stopped the rest of the time.

![Units tab with the fleet summary, filter bar, live map and units side list](assets/en/dashboard-live-map.png)

When many units are close together they are grouped into a **cluster** showing a count; zoom in or click the cluster to break it apart into individual markers. The map centres itself on your fleet when it first loads.

Click any marker to select that unit, open its details panel, and centre the map on it. The selected unit is ringed on the map. Selecting a row in the [units side list](#the-units-side-list) also selects the unit and centres the map on it.

## Unit details

Selecting a unit opens a panel at the bottom of the map with the unit's latest details; close it with the **X**. Depending on what the device reports, you may see:

- The unit **Name**, its status (**Moving**, **Stopped** or **Offline**) and its unit type.
- **Last Report** as a friendly "just now / X min ago" note, with the full date and time under the address.
- **Speed** in km/h, **Heading** (while moving) and **Altitude**.
- **Mileage**, **Temperature**, **Hourmeter**, **ACC Status** (ignition On/Off), and **Satellites** — only when the device sends them.
- **Address** — the street address for the position. If no address is stored yet, the panel instead shows the **Location** (city, state, country) or the raw coordinates with a **Resolve address** button; click it to look up the street address on demand.
- Two quick-action buttons: **Share on WhatsApp** (sends a Google Maps link to the location) and **Street View** (opens Google Street View at that spot).

![Unit details card open at the bottom of the map](assets/en/dashboard-unit-detail.png)

## Map overlays

Three overlays can be switched on independently, each from its chip on the map.

**Points of Interest** — click the **Points of Interest** chip to show your saved locations (warehouses, fuel stations, client sites, and so on) on the map. They load the first time you turn the overlay on.

**Geofences** — click the **Geofences** chip to switch the geofence overlay on and off. Your geofences then appear as coloured shapes over the map. See [Geofences](topic:geofences) for how to create and colour them.

**Trail** — click the **Trail** chip to draw a short breadcrumb line of the most recent positions for the **selected** unit, so you can see where it has just been. Select a unit first.

## Follow mode

Click the **Follow** chip to keep the map centred on the selected unit as new positions arrive. Follow is only available once you have selected a unit; the chip stays disabled until then. Panning (dragging) the map yourself turns Follow off again.

## Map controls

Small controls sit on the map itself:

- **Zoom** (top-right) — zoom the map in and out.
- **Fullscreen** (top-right) — expand the map to fill the screen; click again to exit.
- **Measure distance** (top-right) — measure the distance between points you click on the map, in metric units.
- **Scale bar** (bottom-left) — shows the current map scale in metric units.

The map also tries to use your browser location as a starting centre, and it follows the application's light/dark theme, so switching the app to dark mode also darkens the map tiles.

## Auto-refresh and the countdown

When automatic refresh is enabled for your account, a **Live** indicator on the map (for example `Live 45 s`) counts down to the next refresh. When it reaches zero, TrackHub reloads all positions and the **In Geofence** count, then restarts the countdown. The refresh interval is an account setting managed by your administrator. If automatic refresh is switched off, no indicator is shown and positions update when you reload the page. A failed refresh keeps the last known positions on the map rather than blanking it.

## The units side list

On the right is a scrollable list of all your units, with columns:

- **St.** — a status mark matching the map: a green arrow when moving, an amber square when stopped, a grey ring when offline.
- **Name** — the unit name or plate.
- **Date Time** — time of its last report.
- **Speed (Km/Hr)**.

Click a row to select that unit, highlight it, and centre the map on it. The **Search** box at the top right filters this list. The list header shows how many units you have, with a count per unit type underneath (for example *Truck 12 · Car 4*).

## Why a unit is missing from the map

The map shows **units**, not devices. A GPS device only appears once two things are true, and a missing one of them looks exactly like a broken connection even though the provider is working normally:

1. **The device is linked to a unit.** Synchronising a connection fills the device list, but a device on its own has nothing to draw. Link it on the [GPS integration](topic:gps-integration) page.
2. **The unit is in one of your groups.** You only see units in the groups you belong to. A unit in no group, or in a group you are not a member of, is invisible to you however healthy its device is — an administrator sees it and you do not.

Check them in that order. If the device list is populated but the map is empty, it is almost always the link or the group rather than the GPS provider. A Manager can fix both: link the device under GPS integration, then put the unit in the right group from [Account Management](topic:units-devices).

Viewing the live map requires access to positions. See [Roles and permissions](topic:roles-and-permissions).
