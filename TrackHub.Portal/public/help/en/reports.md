---
id: reports
title: Reports
description: Pick a report from the catalog, set its filters, then preview it on screen or export to Excel or PDF.
category: operation
screens: [reports]
related: [dashboard-trips-replay, units-devices, staff-workforce, trip-management]
tags: [reports, export, excel, pdf, preview, filters]
order: 40
---

# Reports

Reports turn your fleet data — positions, geofence activity, GPS integration health, documents, staff, trips, and account administration — into a table you can preview on screen or download. Which reports you see, and the data inside them, depend on your account features, role, and groups, so you may see fewer than the full catalog. See [Roles and permissions](topic:roles-and-permissions).

## Opening Reports

Open **Reports** from the left-hand menu. The screen has the report catalog on the left and, once you pick a report, its filters (and any preview) on the right.

## Choosing a report

The catalog groups reports into collapsible categories — **Operations**, **GPS**, **Documents**, **Workforce**, **Trips**, and **Administration**. The first category is expanded for you; click a category heading to expand or collapse it.

Above the catalog, the search box finds a report by its name or description. The star on each report pins it to **Favorites**, which stays at the top of the list; **Recently used** follows. When you open a report its filters come back with what you last used, except the dates.

![Report catalog with the Trips category open and the filter panel](assets/en/report-filters.png)

Each report is a card showing its name, a one-line description, and format badges: every report offers **XLSX** (Excel), and reports that also support PDF show a **PDF** badge. Click a report card to select it; its filter panel opens on the right. Nothing is selected until you click a report.

## The report catalog

The reports TrackHub can offer include the following. The exact list is driven by your account and permissions. The trip reports appear only when trip management is enabled — see [Trips and route planning](topic:trip-management).

### Operations

- **Units Report** – latest known position of every unit in your account.
- **Position Record** – historical position records for a unit over a date range.
- **Units in Geofence** – units currently located inside a geofence.
- **Geofence Events** – geofence entry and exit events for a unit over a date range.

### GPS

- **GPS Provider Health Summary** – uptime, latency, and failure summary per GPS provider.
- **GPS Provider Sync History** – per-run synchronization history for GPS providers.
- **GPS Sync Statistics** – daily synchronization statistics aggregated by provider.
- **GPS Synchronized Device Inventory** – full inventory of synchronized GPS devices and their assignment.
- **GPS Recently Added Devices** – GPS devices first detected within the selected window.
- **GPS Unassigned Devices** – synchronized GPS devices not yet assigned to a unit.
- **GPS Ignored Devices** – synchronized GPS devices marked as ignored.
- **GPS Assignment History** – history of device-to-unit assignments over a date range.
- **GPS Latest Position Freshness** – how recently each device last reported a position.
- **GPS Position History** – detailed position history for a unit or device.

### Documents

- **Expiring Documents** – active documents expiring within the selected number of days.
- **Missing Required Documents** – units missing one or more required document types.
- **Document Share Activity** – public-link share activity and access counts for documents.
- **Document Upload Volume** – document upload counts by category over a date range.

### Workforce

- **Staff Registry** – complete staff registry with license, employee code and default unit.
- **Qualification Expirations** – staff qualifications expiring within the selected number of days.
- **Staff Assignment History** – time-bounded staff-to-unit assignment history over a date range.

The whole **Workforce** category needs the workforce feature; without it the category is not in the catalog at all. **Qualification Expirations** is the only one of the three that offers PDF as well as Excel. These reports contain personal data, so running them is recorded in your account's audit trail. See [Staff and workforce](topic:staff-workforce).

### Trips

- **Trip Summary** – trips over a date range with planned versus actual start, end, distance and estimated toll.
- **Trip Stop Detail** – stop-level detail for each trip: planned window, arrival, departure, dwell and delivery outcomes.
- **Trip On-Time Performance** – on-time percentage, average delay and delayed-stop counts by unit, staff and customer.
- **Trip Stop Dwell** – dwell time distribution per stop and customer over a date range.
- **Trip Toll Cost** – estimated toll by trip, route, station and vehicle class, flagging stations with no tariff.
- **Proof of Delivery Register** – proof-of-delivery register with receiver, capture time, location and document count.

The whole **Trips** category needs the trip management feature; without it the category is not in the catalog at all. **Trip On-Time Performance** and **Trip Toll Cost** are the two that offer PDF as well as Excel. All six respect the same group visibility as the dispatch board, so you only ever see trips for units in your groups. See [Trips and route planning](topic:trip-management).

### Administration

- **Accounts by Status** – accounts grouped by lifecycle status.
- **Feature Enablement Matrix** – enabled features and tiers across all accounts.
- **Group Membership Export** – group membership of users and units for your account.

## Filling in the filters

The filter panel shows only the fields a report actually needs; a report that needs nothing shows just the action buttons. Possible fields are:

- **Unit** – restricts the report to a single unit. Type to search; leave it on **All** for every unit.
- **GPS connection** – restricts the report to one GPS connection, or **All**.
- **Geofence** – restricts the report to one geofence, or **All** (used by Geofence Events).
- **Device ID** – a device identifier, entered as free text.
- **Status** – an account lifecycle status (used by the Accounts by Status report).
- **From** / **To** – the start and end date-and-time of the reporting period.
- **Max Rows** – a cap on how many rows to return.
- **Within Days** – a rolling window in days (for "recently" or "expiring" reports).
- **Lookback Hours** – how many hours back to summarise.

## Preview, Excel, and PDF

The filter panel has up to three action buttons:

- **Preview** – runs the report and shows the results in a table on the right, with a **Total rows** count. If the preview is capped, a notice tells you it is limited to the first rows shown — narrow your filters or export to Excel for the full dataset.
- **Export Excel** – downloads the report as an Excel (`.xlsx`) file named after the report.
- **Export PDF** – downloads a formatted PDF. This button appears only for reports that support PDF (the ones with a **PDF** badge in the catalog).

Open Excel files in Excel, Google Sheets, or any spreadsheet app. If an export would be very large, tighten the date range or the unit selection and run it again — very large exports are refused with a message asking you to narrow the filters.
