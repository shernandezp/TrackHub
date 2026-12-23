/**
* Copyright (c) 2026 Sergio Hernandez. All rights reserved.
*
*  Licensed under the Apache License, Version 2.0 (the "License").
*  You may not use this file except in compliance with the License.
*  You may obtain a copy of the License at
*
*      http://www.apache.org/licenses/LICENSE-2.0
*
*  Unless required by applicable law or agreed to in writing, software
*  distributed under the License is distributed on an "AS IS" BASIS,
*  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
*  See the License for the specific language governing permissions and
*  limitations under the License.
*/

import { useMemo, useState } from "react";
import Card from "@mui/material/Card";
import Icon from "@mui/material/Icon";
import IconButton from "@mui/material/IconButton";
import { useTranslation } from 'react-i18next';
import ArgonBox from "components/ArgonBox";
import ArgonBadge from "components/ArgonBadge";
import ArgonTypography from "components/ArgonTypography";
import TableAccordion from "controls/Accordions/TableAccordion";
import type { Report } from "api/manager/reports";
import { reportLabels } from 'utils/reportUtils';
import ServerSearch from 'controls/Tables/ServerSearch';
import { foldText } from 'utils/textSearch';

interface ReportCatalogProps {
  reports: Report[];
  selectedReport?: string;
  onSelect: (report: Report) => void;
}

/** Preserves the server's category order (reports arrive ordered by category). */
function groupByCategory(reports: Report[]): [string, Report[]][] {
  const groups = new Map<string, Report[]>();
  for (const report of reports) {
    const bucket = groups.get(report.category);
    if (bucket) {
      bucket.push(report);
    } else {
      groups.set(report.category, [report]);
    }
  }
  return [...groups.entries()];
}

const RECENT_REPORTS_KEY = 'trackhub.recentReports';
const FAVORITE_REPORTS_KEY = 'trackhub.favoriteReports';

function readCodes(storageKey: string): string[] {
  try {
    const stored: unknown = JSON.parse(window.localStorage.getItem(storageKey) ?? '[]');
    return Array.isArray(stored) ? stored.filter((code): code is string => typeof code === 'string') : [];
  } catch {
    return [];
  }
}

function rememberReport(code: string): string[] {
  const recent = [code, ...readCodes(RECENT_REPORTS_KEY).filter((other) => other !== code)].slice(0, 5);
  window.localStorage.setItem(RECENT_REPORTS_KEY, JSON.stringify(recent));
  return recent;
}

function toggleFavorite(code: string): string[] {
  const current = readCodes(FAVORITE_REPORTS_KEY);
  const next = current.includes(code) ? current.filter((other) => other !== code) : [...current, code];
  window.localStorage.setItem(FAVORITE_REPORTS_KEY, JSON.stringify(next));
  return next;
}

function ReportRow({
  report,
  selected,
  favorite,
  onSelect,
  onFavorite,
}: {
  report: Report;
  selected: boolean;
  favorite: boolean;
  onSelect: (report: Report) => void;
  onFavorite: (code: string) => void;
}) {
  const { t } = useTranslation();
  const { name, description } = reportLabels(t, report);

  return (
    <ArgonBox
      onClick={() => onSelect(report)}
      px={2}
      py={1.5}
      mb={1}
      sx={{
        cursor: 'pointer',
        borderRadius: 'md',
        border: ({ borders }) => `${borders.borderWidth[1]} solid ${borders.borderColor}`,
        backgroundColor: ({ palette }) => (selected ? palette.action.selected : 'transparent'),
        '&:hover': {
          backgroundColor: ({ palette }) => (selected ? palette.action.selected : palette.action.hover),
        },
      }}
    >
      <ArgonBox display="flex" alignItems="center" justifyContent="space-between" flexWrap="wrap" gap={1}>
        <ArgonBox>
          <ArgonTypography variant="button" fontWeight="medium">
            {name}
          </ArgonTypography>
          <ArgonTypography variant="caption" color="secondary" display="block">
            {description}
          </ArgonTypography>
        </ArgonBox>
        <ArgonBox display="flex" alignItems="center" gap={0.5}>
          <IconButton
            size="small"
            aria-label={t(favorite ? 'reports.unpin' : 'reports.pin')}
            title={t(favorite ? 'reports.unpin' : 'reports.pin')}
            aria-pressed={favorite}
            data-testid={`report-pin-${report.code}`}
            onClick={(event) => {
              event.stopPropagation();
              onFavorite(report.code);
            }}
          >
            <Icon fontSize="small" color={favorite ? 'warning' : 'disabled'}>{favorite ? 'star' : 'star_border'}</Icon>
          </IconButton>
          <ArgonBadge badgeContent="XLSX" color="success" size="xs" container />
          {report.supportsPdf && (
            <ArgonBadge badgeContent="PDF" color="error" size="xs" container />
          )}
        </ArgonBox>
      </ArgonBox>
    </ArgonBox>
  );
}

function ReportCatalog({ reports, selectedReport, onSelect }: ReportCatalogProps) {
  const { t } = useTranslation();
  const grouped = useMemo(() => groupByCategory(reports), [reports]);
  const [expanded, setExpanded] = useState<string | null>(grouped.length > 0 ? grouped[0][0] : null);
  // Find a report by name, and keep the ones this user runs at hand.
  const [search, setSearch] = useState('');
  const [recentCodes, setRecentCodes] = useState<string[]>(() => readCodes(RECENT_REPORTS_KEY));
  const [favoriteCodes, setFavoriteCodes] = useState<string[]>(() => readCodes(FAVORITE_REPORTS_KEY));
  const pin = (code: string) => setFavoriteCodes(toggleFavorite(code));
  const favorites = favoriteCodes.flatMap((code) => reports.filter((report) => report.code === code));
  const select = (report: Report) => {
    setRecentCodes(rememberReport(report.code));
    onSelect(report);
  };
  const needle = foldText(search.trim());
  const matches = needle
    ? reports.filter((report) => {
        const { name, description } = reportLabels(t, report);
        return foldText(`${name} ${description}`).includes(needle);
      })
    : recentCodes.filter((code) => !favoriteCodes.includes(code)).flatMap((code) => reports.filter((report) => report.code === code));

  if (reports.length === 0) {
    return (
      <Card>
        <ArgonBox p={3}>
          <ArgonTypography variant="button" color="secondary">
            {t('reports.noReports')}
          </ArgonTypography>
        </ArgonBox>
      </Card>
    );
  }

  return (
    <ArgonBox>
      <ArgonBox mb={2}>
        <ServerSearch value={search} onChange={setSearch} />
      </ArgonBox>
      {!needle && favorites.length > 0 ? (
        <Card sx={{ mb: 2 }} data-testid="report-favorites">
          <ArgonBox p={2}>
            <ArgonTypography variant="button" fontWeight="medium" display="block" mb={1}>
              {t('reports.favorites')}
            </ArgonTypography>
            {favorites.map((report) => (
              <ReportRow key={report.code} report={report} selected={selectedReport === report.code} favorite onSelect={select} onFavorite={pin} />
            ))}
          </ArgonBox>
        </Card>
      ) : null}
      {matches.length > 0 || needle ? (
        <Card sx={{ mb: 2 }} data-testid="report-matches">
          <ArgonBox p={2}>
            <ArgonTypography variant="button" fontWeight="medium" display="block" mb={1}>
              {needle ? t('reports.searchResults', { count: matches.length }) : t('reports.recent')}
            </ArgonTypography>
            {matches.map((report) => (
              <ReportRow key={report.code} report={report} selected={selectedReport === report.code} favorite={favoriteCodes.includes(report.code)} onSelect={select} onFavorite={pin} />
            ))}
          </ArgonBox>
        </Card>
      ) : null}
      {!needle && grouped.map(([category, categoryReports]) => {
        const categoryKey = `reportCategories.${category.toLowerCase()}` as 'reportCategories.operations';
        return (
          <TableAccordion
            key={category}
            sectionKey={`report-category-${category.toLowerCase()}`}
            title={t(categoryKey)}
            expanded={expanded === category}
            setExpanded={(isOpen) => setExpanded(isOpen ? category : null)}
          >
            {categoryReports.map((report) => (
              <ReportRow
                key={report.code}
                report={report}
                selected={selectedReport === report.code}
                favorite={favoriteCodes.includes(report.code)}
                onSelect={select}
                onFavorite={pin}
              />
            ))}
          </TableAccordion>
        );
      })}
    </ArgonBox>
  );
}

export default ReportCatalog;
