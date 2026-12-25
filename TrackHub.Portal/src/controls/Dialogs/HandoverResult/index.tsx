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

import { useTranslation } from 'react-i18next';
import Alert from '@mui/material/Alert';
import Icon from '@mui/material/Icon';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import { useClipboardCopy } from 'utils/useClipboardCopy';
import { handoverKind, handoverMessage, type AddedSecrets } from 'utils/userHandover';

interface HandoverResultProps {
  added: AddedSecrets;
  emailAddress: string;
  /** Shown above the message when a later step of the same dialog did not finish. */
  warning?: string;
}

// The last step of every "add person" dialog: the message to send, shown once.
function HandoverResult({ added, emailAddress, warning }: HandoverResultProps) {
  const { t } = useTranslation();
  const { copied, copy } = useClipboardCopy();
  const kind = handoverKind(added);
  const message = handoverMessage(t, added, emailAddress, window.location.origin);

  return (
    <ArgonBox data-testid="handover-result" data-handover-kind={kind}>
      {warning && (
        <Alert severity="warning" sx={{ mb: 2 }}>
          {warning}
        </Alert>
      )}
      <ArgonTypography variant="button" fontWeight="medium">
        {t(`userHandover.title.${kind}`)}
      </ArgonTypography>
      <ArgonBox
        component="pre"
        mt={1}
        mb={2}
        p={2}
        data-testid="handover-message"
        sx={({ borders: { borderWidth, borderColor, borderRadius } }) => ({
          border: `${borderWidth[1]} solid ${borderColor}`,
          borderRadius: borderRadius.md,
          fontFamily: 'inherit',
          fontSize: '0.875rem',
          whiteSpace: 'pre-wrap',
          wordBreak: 'break-word',
        })}
      >
        {message}
      </ArgonBox>
      {kind !== 'alreadyMember' && (
        <>
          <ArgonButton variant="outlined" color="dark" size="small" onClick={() => copy(message)} data-testid="handover-copy">
            <Icon fontSize="small" sx={{ mr: 0.5 }}>
              {copied ? 'check' : 'content_copy'}
            </Icon>
            {copied ? t('userHandover.copied') : t('userHandover.copy')}
          </ArgonButton>
          <ArgonTypography component="p" variant="caption" color="secondary" mt={2}>
            {t('userHandover.shownOnce')}
          </ArgonTypography>
        </>
      )}
    </ArgonBox>
  );
}

export default HandoverResult;
