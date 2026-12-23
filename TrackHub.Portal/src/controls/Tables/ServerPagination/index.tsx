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

import Icon from '@mui/material/Icon';
import { useTranslation } from 'react-i18next';
import ArgonBox from 'components/ArgonBox';
import ArgonTypography from 'components/ArgonTypography';
import ArgonPagination from 'components/ArgonPagination';
import { PAGE_SIZE_OPTIONS, setPageSizePreference, usePageSize } from 'controls/Tables/pageSize';

/**
 * The shared `Table` pages, filters and sorts client-side, so a screen reading one server page
 * turns that off (`serverPaged`) and renders this instead; otherwise the built-in pager silently
 * pages within the page.
 */
export interface ServerPaginationProps {
  page: number;
  pageSize: number;
  /** Total rows matching the current server filters. */
  totalCount: number;
  pageLength?: number;
  onPageChange: (page: number) => void;
}

function ServerPagination({
  page,
  pageSize: defaultPageSize,
  totalCount,
  pageLength,
  onPageChange,
}: ServerPaginationProps) {
  const { t } = useTranslation();
  const pageSize = usePageSize(defaultPageSize);

  const from = (pageLength ?? totalCount) === 0 ? 0 : page * pageSize + 1;
  const to = Math.min((page + 1) * pageSize, totalCount);
  const hasNext = to < totalCount;

  return (
    <ArgonBox display="flex" justifyContent="space-between" alignItems="center" flexWrap="wrap" rowGap={0.5} mt={1}>
      <ArgonTypography variant="caption" color="secondary" sx={{ whiteSpace: 'nowrap' }}>
        {t('generic.showing', { from, to, total: totalCount })}
      </ArgonTypography>
      {/* Rows-per-page selector, shared by every server-paged list */}
      <ArgonBox display="flex" alignItems="center" gap={1} ml="auto" mr={2}>
        <ArgonTypography variant="caption" color="secondary" sx={{ whiteSpace: 'nowrap' }}>
          {t('table.rowsPerPage')}
        </ArgonTypography>
        <select
          aria-label={t('table.rowsPerPage')}
          data-testid="pagination-page-size"
          value={pageSize}
          onChange={(event) => {
            setPageSizePreference(Number(event.target.value));
            onPageChange(0);
          }}
        >
          {[...new Set([...PAGE_SIZE_OPTIONS, pageSize])].sort((a, b) => a - b).map((size) => (
            <option key={size} value={size}>{size}</option>
          ))}
        </select>
      </ArgonBox>
      <ArgonPagination>
        <ArgonPagination
          item
          aria-label={t('generic.previousPage')}
          data-testid="pagination-previous"
          onClick={() => onPageChange(Math.max(0, page - 1))}
          disabled={page === 0}
        >
          <Icon>keyboard_arrow_left</Icon>
        </ArgonPagination>
        <ArgonPagination
          item
          aria-label={t('generic.nextPage')}
          data-testid="pagination-next"
          onClick={() => hasNext && onPageChange(page + 1)}
          disabled={!hasNext}
        >
          <Icon>keyboard_arrow_right</Icon>
        </ArgonPagination>
      </ArgonPagination>
    </ArgonBox>
  );
}

export default ServerPagination;
