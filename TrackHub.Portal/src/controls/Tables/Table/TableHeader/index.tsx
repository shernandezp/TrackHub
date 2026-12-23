/**
* Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

import ArgonBox from "components/ArgonBox";
import typography from "assets/theme/base/typography";
import borders from "assets/theme/base/borders";
import { TableRow } from "@mui/material";
import { visuallyHidden } from "@mui/utils";
import Icon from "@mui/material/Icon";
import type { TableColumn } from "controls/Tables/Table";
import type { ServerSort } from "controls/Tables/useServerSort";

export interface TableHeaderProps {
  columns: TableColumn[];
  orderBy: string;
  order: string;
  handleSort: (name: string) => void;
  /** Server-paged tables pass `false`: the sort would only reorder the loaded page. */
  sortable?: boolean;
  serverSort?: ServerSort;
  compact?: boolean;
}

const TableHeader = ({ columns, orderBy, order, handleSort, sortable = true, serverSort, compact = false }: TableHeaderProps) => {
  const { size, fontWeightMedium } = typography;
  const { borderWidth } = borders;

  return (
    <ArgonBox component="thead">
      <TableRow>
        {columns
          .filter(({ name }) => name !== "id") // Hide the id column
          .map(({ name, title, align, width, hideTitle, sortKey }, key) => {
            // The sorted column says so, and a server-sorted list offers only the columns it can order.
            const sorts = serverSort ? Boolean(sortKey) : sortable;
            const active = serverSort ? Boolean(sortKey) && serverSort.by === sortKey : sortable && orderBy === name;
            const descending = serverSort ? serverSort.descending : order === "desc";
            const sort = () => (serverSort && sortKey ? serverSort.onChange(sortKey) : handleSort(name));
            let pl;
            let pr;

            if (key === 0) {
              pl = 3;
              pr = 3;
            } else if (key === columns.length - 1) {
              pl = 3;
              pr = 3;
            } else {
              pl = 1;
              pr = 1;
            }

            return (
              <ArgonBox
                key={name}
                component="th"
                width={width || "auto"}
                pt={compact ? 0.75 : 1.5}
                pb={compact ? 0.5 : 1.25}
                pl={compact ? 1 : pl}
                pr={compact ? 1 : pr}
                textAlign={align}
                fontSize={size.xs}
                fontWeight={fontWeightMedium}
                color="secondary"
                sx={({ palette: { grey }, borders: { borderColor } }) => ({
                  borderBottom: `${borderWidth[1]} solid ${borderColor}`,
                  position: "sticky",
                  top: 0,
                  backgroundColor: grey[100],
                  zIndex: 10,
                })}
                onClick={sorts ? sort : undefined}
                onKeyDown={sorts ? (event: React.KeyboardEvent) => { if (event.key === "Enter" || event.key === " ") { event.preventDefault(); sort(); } } : undefined}
                tabIndex={sorts && !hideTitle && title && !/^actions?$/.test(name) ? 0 : undefined}
                aria-sort={active ? (descending ? "descending" : "ascending") : undefined}
                style={{ cursor: sorts ? "pointer" : "default" }}
              >
                {hideTitle ? (
                  <ArgonBox component="span" sx={visuallyHidden}>{title ?? name}</ArgonBox>
                ) : (
                  title ?? name
                )}
                {sorts && !hideTitle && (active || serverSort) && (
                  <Icon aria-hidden fontSize="inherit" sx={{ ml: 0.25, verticalAlign: "middle", opacity: active ? 1 : 0.45 }}>
                    {active ? (descending ? "arrow_downward" : "arrow_upward") : "unfold_more"}
                  </Icon>
                )}
              </ArgonBox>
            );
          })}
      </TableRow>
    </ArgonBox>
  );
};

export default TableHeader;
