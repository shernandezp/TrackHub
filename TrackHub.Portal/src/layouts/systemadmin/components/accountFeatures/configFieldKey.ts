import type { ConfigFieldDef } from 'layouts/systemadmin/components/accountFeatures';

/** A flat key rather than a nested object: `useForm` writes keys straight off `event.target.name`. */
export const configFieldKey = (field: ConfigFieldDef): string => `config.${field.name}`;
