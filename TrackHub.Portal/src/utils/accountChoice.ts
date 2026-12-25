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

// The account the person last chose to work in. It outlives the tab because the sign-in page is a
// navigation; the server ignores a choice the sign-in can no longer use.
const ACCOUNT_CHOICE_KEY = 'trackhub_account';

export const readAccountChoice = (): string | null => localStorage.getItem(ACCOUNT_CHOICE_KEY);

export const rememberAccountChoice = (accountId: string): void => localStorage.setItem(ACCOUNT_CHOICE_KEY, accountId);

export const clearAccountChoice = (): void => localStorage.removeItem(ACCOUNT_CHOICE_KEY);
