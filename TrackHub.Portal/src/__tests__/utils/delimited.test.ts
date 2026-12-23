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

import { parseDelimited, parseLooseDate, parseLooseNumber } from 'utils/delimited';

describe('parseDelimited', () => {
  it('reads a spreadsheet copy, which arrives with tabs', () => {
    expect(parseDelimited('Nombre\tTipo\nTR-01\tCamión\n')).toEqual([
      ['Nombre', 'Tipo'],
      ['TR-01', 'Camión'],
    ]);
  });

  it('reads a semicolon file and keeps a quoted cell with its delimiter and quotes', () => {
    expect(parseDelimited('\uFEFFNombre;Dirección\r\n"Bodega ""Norte""";"Calle 26; piso 2"\r\n')).toEqual([
      ['Nombre', 'Dirección'],
      ['Bodega "Norte"', 'Calle 26; piso 2'],
    ]);
  });

  it('drops blank lines and trims cells', () => {
    expect(parseDelimited('a,b\n\n  1 , 2  \n,\n')).toEqual([
      ['a', 'b'],
      ['1', '2'],
    ]);
  });
});

describe('loose values', () => {
  it('takes a decimal comma or point', () => {
    expect(parseLooseNumber('4,6486')).toBe(4.6486);
    expect(parseLooseNumber('-74.1014')).toBe(-74.1014);
    expect(parseLooseNumber('norte')).toBeUndefined();
  });

  it('takes a date as people write it or as ISO, and refuses one that does not exist', () => {
    expect(parseLooseDate('31/12/2027')).toBe('2027-12-31');
    expect(parseLooseDate('2027-1-5')).toBe('2027-01-05');
    expect(parseLooseDate('31/02/2027')).toBeUndefined();
    expect(parseLooseDate('pronto')).toBeUndefined();
  });
});

describe('a file of rejected rows loaded again', () => {
  it('reads back a negative coordinate the export guarded with an apostrophe', () => {
    const [, row] = parseDelimited("Nombre,Longitud\nBodega,'-74.1014\n");
    expect(parseLooseNumber(row[1])).toBe(-74.1014);
  });
});
