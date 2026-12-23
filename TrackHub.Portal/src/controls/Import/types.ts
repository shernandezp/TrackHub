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

export interface ImportField {
  key: string;
  label: string;
  required?: boolean;
  /** Shown in the template's sample row. */
  example: string;
}

/** One kind of record a spreadsheet can bring in. `Row` is what `save` needs for one line. */
export interface ImportDefinition<Row> {
  key: string;
  title: string;
  fields: ImportField[];
  /** Reads one line: the record to save, or the reason (already in the user's language) it cannot be. */
  read: (values: Record<string, string>) => Row | string;
  /** What makes two lines the same record, to catch a repeat inside the file. */
  identity: (row: Row) => string;
  /** Resolves with a note when the record was created but something beside it was not, so the line is not loaded twice. */
  save: (row: Row) => Promise<string | void>;
}
