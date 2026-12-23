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

import { useMemo, useState } from 'react';
import type { ChangeEvent } from 'react';
import { useTranslation } from 'react-i18next';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import LinearProgress from '@mui/material/LinearProgress';
import ArgonBadge from 'components/ArgonBadge';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import Table from 'controls/Tables/Table';
import { ApiError } from 'api/core/errors';
import { downloadCsv } from 'utils/csvUtils';
import { parseDelimited } from 'utils/delimited';
import { foldText } from 'utils/textSearch';
import type { ImportDefinition } from './types';

interface ImportDialogProps<Row> {
  definition: ImportDefinition<Row>;
  onClose: () => void;
  /** Called once when at least one record was created. */
  onImported: () => void;
}

interface Line<Row> {
  number: number;
  cells: string[];
  row?: Row;
  reason?: string;
  note?: string;
}

const NONE = '-1';
const MAX_PREVIEW_ROWS = 200;

/** Headers are matched by meaning, not spelling: `Teléfono`, `telefono` and `phone` are the same column. */
const guessColumn = (headers: string[], label: string, key: string): number =>
  headers.findIndex((header) => [label, key].some((name) => foldText(header) === foldText(name)));

function ImportDialog<Row>({ definition, onClose, onImported }: ImportDialogProps<Row>) {
  const { t } = useTranslation();
  const [text, setText] = useState('');
  const [fileName, setFileName] = useState('');
  const [table, setTable] = useState<string[][] | null>(null);
  const [mapping, setMapping] = useState<Record<string, number>>({});
  const [progress, setProgress] = useState<number | null>(null);
  const [outcome, setOutcome] = useState<{ created: number; rejected: Line<Row>[]; noted: Line<Row>[] } | null>(null);

  const headers = table?.[0] ?? [];

  const lines = useMemo<Line<Row>[]>(() => {
    if (!table) return [];
    const seen = new Set<string>();
    return table.slice(1).map((cells, index) => {
      const values = Object.fromEntries(definition.fields.map((field) => [field.key, cells[mapping[field.key]] ?? '']));
      const missing = definition.fields.find((field) => field.required && !values[field.key]);
      if (missing) return { number: index + 2, cells, reason: t('import.missing', { field: missing.label }) };

      const read = definition.read(values);
      if (typeof read === 'string') return { number: index + 2, cells, reason: read };

      const identity = foldText(definition.identity(read));
      if (seen.has(identity)) return { number: index + 2, cells, reason: t('import.repeated') };
      seen.add(identity);
      return { number: index + 2, cells, row: read };
    });
  }, [table, mapping, definition, t]);

  const valid = lines.filter((line) => line.row !== undefined);
  const rejected = lines.filter((line) => line.row === undefined);
  const unmapped = definition.fields.filter((field) => field.required && (mapping[field.key] ?? -1) < 0);

  const load = (content: string) => {
    const parsed = parseDelimited(content);
    setTable(parsed.length > 1 ? parsed : null);
    setMapping(Object.fromEntries(definition.fields.map((field) => [field.key, guessColumn(parsed[0] ?? [], field.label, field.key)])));
    setOutcome(null);
  };

  const handleFile = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) return;
    const content = await file.text();
    setFileName(file.name);
    setText(content);
    load(content);
  };

  const commit = async () => {
    const failed: Line<Row>[] = [];
    const noted: Line<Row>[] = [];
    let created = 0;
    setProgress(0);
    for (const [index, line] of valid.entries()) {
      try {
        const note = await definition.save(line.row as Row);
        created += 1;
        if (note) noted.push({ ...line, note });
      } catch (error) {
        const key = error instanceof ApiError ? error.i18nKey : undefined;
        failed.push({ ...line, row: undefined, reason: key ? t(key as 'errors.unexpected') : error instanceof Error ? error.message : String(error) });
      }
      setProgress(Math.round(((index + 1) / valid.length) * 100));
    }
    setProgress(null);
    setOutcome({ created, noted, rejected: [...rejected, ...failed].sort((a, b) => a.number - b.number) });
    if (created > 0) onImported();
  };

  const downloadTemplate = () =>
    downloadCsv(
      `${definition.key}.csv`,
      definition.fields.map((field) => field.label),
      [definition.fields.map((field) => field.example)]
    );

  const downloadRejected = (rows: Line<Row>[]) =>
    downloadCsv(
      `${definition.key}-${t('import.rejectedFile')}.csv`,
      [...headers, t('import.reason')],
      rows.map((line) => [...headers.map((_, index) => line.cells[index] ?? ''), line.reason ?? ''])
    );

  const preview = (rows: Line<Row>[]) => (
    <Table
      compact
      scrollable
      horizontalScroll
      maxHeight="320px"
      maxScrollableRows={MAX_PREVIEW_ROWS}
      columns={[
        { name: 'line', title: t('import.line') },
        { name: 'status', title: t('import.status') },
        ...headers.map((header, index) => ({ name: `c${index}`, title: header })),
        { name: 'id' },
      ]}
      rows={rows.map((line) => ({
        line: <ArgonTypography variant="caption">{line.number}</ArgonTypography>,
        status: line.reason ?? line.note ? (
          <ArgonTypography variant="caption" color={line.reason ? 'error' : 'warning'}>
            {line.reason ?? line.note}
          </ArgonTypography>
        ) : (
          <ArgonBadge variant="gradient" color="success" size="xs" container badgeContent={t('import.ready')} />
        ),
        ...Object.fromEntries(
          headers.map((_, index) => [`c${index}`, <ArgonTypography key={index} variant="caption">{line.cells[index] ?? ''}</ArgonTypography>])
        ),
        id: String(line.number),
      }))}
    />
  );

  return (
    <Dialog open onClose={progress === null ? onClose : undefined} maxWidth="lg" fullWidth data-testid={`import-${definition.key}`}>
      <DialogTitle>{definition.title}</DialogTitle>
      <DialogContent dividers>
        {outcome ? (
          <>
            <ArgonTypography variant="h6" fontWeight="medium" data-testid="import-result">
              {t('import.result', { created: outcome.created, rejected: outcome.rejected.length })}
            </ArgonTypography>
            {outcome.rejected.length > 0 && (
              <>
                <ArgonTypography variant="caption" color="secondary" display="block" mb={1}>
                  {t('import.rejectedHint')}
                </ArgonTypography>
                {preview(outcome.rejected)}
              </>
            )}
            {outcome.noted.length > 0 && (
              <>
                <ArgonTypography variant="caption" color="secondary" display="block" mt={2} mb={1} data-testid="import-noted">
                  {t('import.notedHint', { count: outcome.noted.length })}
                </ArgonTypography>
                {preview(outcome.noted)}
              </>
            )}
          </>
        ) : (
          <>
            <ArgonTypography variant="caption" color="secondary" display="block">
              {t('import.intro')}
            </ArgonTypography>
            <ArgonBox display="flex" alignItems="center" gap={1} flexWrap="wrap" my={1}>
              <ArgonButton variant="outlined" color="info" size="small" onClick={downloadTemplate}>
                {t('import.template')}
              </ArgonButton>
              <ArgonButton component="label" variant="outlined" color="dark" size="small">
                {t('import.file')}
                <input type="file" hidden accept=".csv,.txt,.tsv,text/csv,text/plain" onChange={handleFile} />
              </ArgonButton>
              {fileName && (
                <ArgonTypography variant="caption" color="secondary">
                  {fileName}
                </ArgonTypography>
              )}
            </ArgonBox>
            <textarea
              aria-label={t('import.paste')}
              placeholder={t('import.paste')}
              value={text}
              onChange={(event) => {
                setText(event.target.value);
                load(event.target.value);
              }}
              style={{ width: '100%', minHeight: 90, padding: 8, fontFamily: 'monospace', fontSize: 12, borderRadius: 6 }}
            />

            {table && (
              <>
                <ArgonTypography variant="button" fontWeight="medium" display="block" mt={2}>
                  {t('import.columns')}
                </ArgonTypography>
                <ArgonBox display="grid" gridTemplateColumns="repeat(auto-fill, minmax(220px, 1fr))" gap={1}>
                  {definition.fields.map((field) => (
                    <CustomSelect
                      key={field.key}
                      id={`import-${field.key}`}
                      name={field.key}
                      label={`${field.label}${field.required ? ' *' : ''}`}
                      numericValue={false}
                      value={String(mapping[field.key] ?? -1)}
                      list={[
                        { value: NONE, label: t('import.noColumn') },
                        ...headers.map((header, index) => ({ value: String(index), label: header || `#${index + 1}` })),
                      ]}
                      handleChange={(event) => setMapping((current) => ({ ...current, [field.key]: Number(event.target.value) }))}
                    />
                  ))}
                </ArgonBox>

                <ArgonTypography variant="button" fontWeight="medium" display="block" mt={2} data-testid="import-summary">
                  {t('import.summary', { valid: valid.length, rejected: rejected.length })}
                </ArgonTypography>
                {unmapped.length > 0 && (
                  <ArgonTypography variant="caption" color="warning" display="block">
                    {t('import.unmapped', { fields: unmapped.map((field) => field.label).join(', ') })}
                  </ArgonTypography>
                )}
                {preview([...rejected, ...valid])}
              </>
            )}
            {progress !== null && <LinearProgress variant="determinate" value={progress} sx={{ mt: 2 }} />}
          </>
        )}
      </DialogContent>
      <DialogActions>
        {(outcome?.rejected.length ?? rejected.length) > 0 && table && (
          <ArgonButton variant="text" color="dark" size="small" onClick={() => downloadRejected(outcome?.rejected ?? rejected)}>
            {t('import.downloadRejected')}
          </ArgonButton>
        )}
        <ArgonButton variant="outlined" color="dark" size="small" disabled={progress !== null} onClick={onClose}>
          {outcome ? t('generic.close') : t('generic.cancel')}
        </ArgonButton>
        {!outcome && (
          <ArgonButton color="info" size="small" data-testid="import-commit" disabled={valid.length === 0 || progress !== null} onClick={() => void commit()}>
            {t('import.commit', { count: valid.length })}
          </ArgonButton>
        )}
      </DialogActions>
    </Dialog>
  );
}

export default ImportDialog;
