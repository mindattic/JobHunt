import { useId, useRef, useState, type ClipboardEvent, type KeyboardEvent } from "react";
import { asNode, type Schema, type SchemaNode, type Shape } from "@mindattic/electron-bridge/contract";
import {
  Button,
  Card,
  Checkbox,
  Chip,
  FormRow,
  NumberBox,
  Select,
  TextArea,
  Textbox,
  type ListOption,
} from "@mindattic/electron-react";
import type { FieldKind, FieldNode, FormNode, FormObject, GroupNode, ListNode } from "./profileSections";

/** The schema under optional and nullable wrappers. */
function unwrap(schema: Schema): SchemaNode {
  let node = asNode(schema);
  while (node.kind === "optional" || node.kind === "nullable") node = asNode(node.inner);
  return node;
}

function shapeOf(schema: Schema | undefined): Shape {
  const node = schema && unwrap(schema);
  return node?.kind === "object" ? node.shape : {};
}

function itemShapeOf(schema: Schema | undefined): Shape {
  const node = schema && unwrap(schema);
  return node?.kind === "array" ? shapeOf(node.items) : {};
}

const isObject = (value: unknown): value is FormObject =>
  typeof value === "object" && value !== null && !Array.isArray(value);

/** The empty value of a schema: "", 0, false, the first enum value, [], null, or an object of those. */
export function defaultOf(schema: Schema): unknown {
  const node = asNode(schema);
  switch (node.kind) {
    case "string":
      return "";
    case "number":
    case "integer":
      return 0;
    case "boolean":
      return false;
    case "literal":
      return node.value;
    case "enum":
      return node.values[0];
    case "array":
      return [];
    case "record":
      return {};
    case "nullable":
      return null;
    case "optional":
      return undefined;
    case "object":
      return withDefaults(schema, {});
  }
}

/** `value` with every property its object schema has but `value` lacks filled with that property's empty value. */
export function withDefaults(schema: Schema, value: FormObject): FormObject {
  const out: FormObject = { ...value };
  for (const [key, child] of Object.entries(shapeOf(schema))) {
    const current = value[key];
    if (unwrap(child).kind === "object" && (isObject(current) || current === undefined) && child.kind !== "nullable") {
      out[key] = withDefaults(child, isObject(current) ? current : {});
    } else if (current === undefined && child.kind !== "optional") {
      out[key] = defaultOf(child);
    }
  }
  return out;
}

/** "contractToHire" as "Contract to hire". */
function words(value: string): string {
  const spaced = value.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
}

function kindOf(field: FieldNode, schema: Schema | undefined): FieldKind {
  if (field.kind) return field.kind;
  const node = schema && unwrap(schema);
  switch (node?.kind) {
    case "integer":
    case "number":
      return "number";
    case "boolean":
      return "bool";
    case "enum":
      return "select";
    case "array":
      return "tags";
    default:
      return "text";
  }
}

function optionsOf(field: FieldNode, schema: Schema | undefined): readonly ListOption[] {
  if (field.options) return field.options;
  const node = schema && unwrap(schema);
  return node?.kind === "enum" ? node.values.map((value) => ({ value, label: words(value) })) : [];
}

const isGroup = (node: FormNode): node is GroupNode => "group" in node;
const isList = (node: FormNode): node is ListNode => "list" in node;

interface NodesProps {
  readonly nodes: readonly FormNode[];
  readonly shape: Shape;
  readonly value: FormObject;
  readonly onChange: (next: FormObject) => void;
  /** Dotted path of `value` in the profile, for `errors`. */
  readonly path: string;
  readonly errors: Readonly<Record<string, string>>;
}

/** Fields in a grid, groups and lists in their own cards, as forms.js renderNodes. */
function Nodes({ nodes, shape, value, onChange, path, errors }: NodesProps) {
  const blocks: (FieldNode[] | GroupNode | ListNode)[] = [];
  for (const node of nodes) {
    const last = blocks[blocks.length - 1];
    if (isGroup(node) || isList(node)) blocks.push(node);
    else if (Array.isArray(last)) last.push(node);
    else blocks.push([node]);
  }
  const set = (key: string, next: unknown) => {
    onChange({ ...value, [key]: next });
  };

  return (
    <>
      {blocks.map((block, index) => {
        if (Array.isArray(block)) {
          return (
            <div key={index} className="jobhunt-form-grid">
              {block.map((field) => (
                <Field
                  key={field.key}
                  field={field}
                  schema={shape[field.key]}
                  value={value[field.key]}
                  error={errors[`${path}${field.key}`]}
                  onChange={(next) => {
                    set(field.key, next);
                  }}
                />
              ))}
            </div>
          );
        }
        if (isGroup(block)) {
          const key = block.key;
          const target = key ? (isObject(value[key]) ? (value[key] as FormObject) : {}) : value;
          return (
            <Card key={index} appearance="flat" title={block.group} className="jobhunt-group">
              {block.help && <p className="jobhunt-help">{block.help}</p>}
              <Nodes
                nodes={block.fields}
                shape={key ? shapeOf(shape[key]) : shape}
                value={target}
                path={key ? `${path}${key}.` : path}
                errors={errors}
                onChange={(next) => {
                  if (key) set(key, next);
                  else onChange(next);
                }}
              />
            </Card>
          );
        }
        return (
          <List
            key={index}
            node={block}
            schema={shape[block.key]}
            items={Array.isArray(value[block.key]) ? (value[block.key] as FormObject[]) : []}
            path={`${path}${block.key}.`}
            errors={errors}
            onChange={(next) => {
              set(block.key, next);
            }}
          />
        );
      })}
    </>
  );
}

interface ListProps {
  readonly node: ListNode;
  readonly schema: Schema | undefined;
  readonly items: readonly FormObject[];
  readonly onChange: (next: FormObject[]) => void;
  readonly path: string;
  readonly errors: Readonly<Record<string, string>>;
}

/** A list of cards with move up, move down, remove and add, as forms.js renderList. */
function List({ node, schema, items, onChange, path, errors }: ListProps) {
  const wrap = useRef<HTMLDivElement>(null);
  const shape = itemShapeOf(schema);
  const noun = node.item.toLowerCase();
  const move = (index: number, by: number) => {
    const next = [...items];
    const [item] = next.splice(index, 1);
    if (item) next.splice(index + by, 0, item);
    onChange(next);
  };
  const add = () => {
    const itemSchema = schema && unwrap(schema);
    const blank = itemSchema?.kind === "array" ? withDefaults(itemSchema.items, node.make?.() ?? {}) : {};
    onChange([...items, blank]);
    requestAnimationFrame(() => {
      const cards = wrap.current?.querySelectorAll<HTMLElement>(":scope > .jobhunt-list-item");
      cards?.[cards.length - 1]?.querySelector<HTMLElement>("input, textarea, button[role=combobox]")?.focus();
    });
  };

  return (
    <div ref={wrap} className="jobhunt-list" role="group" aria-label={node.list}>
      {node.help && <p className="jobhunt-help">{node.help}</p>}
      {items.map((item, index) => (
        <Card
          key={index}
          className="jobhunt-list-item"
          title={node.title(item) || `${node.item} ${index + 1}`}
          actions={
            <>
              {index > 0 && (
                <Button size="sm" aria-label="Move up" onClick={() => { move(index, -1); }}>
                  ↑
                </Button>
              )}
              {index < items.length - 1 && (
                <Button size="sm" aria-label="Move down" onClick={() => { move(index, 1); }}>
                  ↓
                </Button>
              )}
              <Button
                size="sm"
                aria-label={`Remove this ${noun}`}
                onClick={() => {
                  onChange(items.filter((_, at) => at !== index));
                }}
              >
                Remove
              </Button>
            </>
          }
        >
          <Nodes
            nodes={node.fields}
            shape={shape}
            value={item}
            path={`${path}${index}.`}
            errors={errors}
            onChange={(next) => {
              onChange(items.map((current, at) => (at === index ? next : current)));
            }}
          />
        </Card>
      ))}
      <div>
        <Button size="sm" onClick={add}>
          + Add {noun}
        </Button>
      </div>
    </div>
  );
}

interface FieldProps {
  readonly field: FieldNode;
  readonly schema: Schema | undefined;
  readonly value: unknown;
  readonly onChange: (next: unknown) => void;
  readonly error: string | undefined;
}

function Field({ field, schema, value, onChange, error }: FieldProps) {
  const kind = kindOf(field, schema);
  const wide = field.wide || kind === "textarea" || kind === "tags" || kind === "multi";
  const className = wide ? "jobhunt-field jobhunt-field--wide" : "jobhunt-field";
  const textValue = typeof value === "string" ? value : value == null ? "" : String(value);

  if (kind === "bool") {
    return (
      <div className={className}>
        <Checkbox checked={value === true} onCheckedChange={onChange}>
          {field.label}
        </Checkbox>
        {field.help && <p className="jobhunt-help">{field.help}</p>}
      </div>
    );
  }

  if (kind === "multi") {
    return (
      <CheckGroup
        className={className}
        label={field.label}
        help={field.help}
        options={optionsOf(field, schema)}
        value={Array.isArray(value) ? (value as string[]) : []}
        onChange={onChange}
      />
    );
  }

  let control;
  switch (kind) {
    case "textarea":
      control = <TextArea rows={field.rows ?? 4} value={textValue} onValueChange={onChange} />;
      break;
    case "select":
      control = <Select options={optionsOf(field, schema)} value={textValue} onValueChange={onChange} />;
      break;
    case "tags":
      control = <Tags value={Array.isArray(value) ? (value as string[]) : []} onChange={onChange} label={field.label} />;
      break;
    case "number": {
      const whole = schema !== undefined && unwrap(schema).kind === "integer";
      const nullable = schema?.kind === "nullable";
      control = (
        <NumberBox
          value={typeof value === "number" ? value : null}
          min={field.min}
          max={field.max}
          step={field.step ?? (whole ? 1 : 0.01)}
          precision={field.precision}
          onValueChange={(next) => {
            onChange(next ?? (nullable ? null : 0));
          }}
        />
      );
      break;
    }
    case "month":
      // Text, not a date picker: a saved "2019" (year only, common in imports) must stay as it is. YYYY or YYYY-MM.
      control = (
        <Textbox
          value={textValue}
          onValueChange={onChange}
          inputMode="numeric"
          autoComplete="off"
          placeholder="YYYY-MM"
          pattern="\d{4}(-(0[1-9]|1[0-2]))?"
          maxLength={7}
        />
      );
      break;
    default:
      control = (
        <Textbox
          type={kind === "text" ? "text" : kind}
          value={textValue}
          onValueChange={onChange}
          autoComplete={field.autoComplete ?? "off"}
          placeholder={field.placeholder}
        />
      );
  }

  return (
    <FormRow className={className} layout="vertical" label={field.label} hint={field.help} error={error}>
      {control}
    </FormRow>
  );
}

interface CheckGroupProps {
  readonly className: string;
  readonly label: string;
  readonly help: string | undefined;
  readonly options: readonly ListOption[];
  readonly value: readonly string[];
  readonly onChange: (next: string[]) => void;
}

/** A named group of check boxes; the values keep the order they were checked in (forms.js multi). */
function CheckGroup({ className, label, help, options, value, onChange }: CheckGroupProps) {
  const id = useId();
  return (
    <div
      className={className}
      role="group"
      aria-labelledby={`${id}-label`}
      aria-describedby={help ? `${id}-help` : undefined}
    >
      <span id={`${id}-label`}>{label}</span>
      <div className="jobhunt-checks">
        {options.map((option) => (
          <Checkbox
            key={option.value}
            checked={value.includes(option.value)}
            onCheckedChange={(checked) => {
              const others = value.filter((current) => current !== option.value);
              onChange(checked ? [...others, option.value] : others);
            }}
          >
            {option.label}
          </Checkbox>
        ))}
      </div>
      {help && (
        <p id={`${id}-help`} className="jobhunt-help">
          {help}
        </p>
      )}
    </div>
  );
}

interface TagsProps {
  readonly value: readonly string[];
  readonly onChange: (next: string[]) => void;
  readonly label: string;
}

/** Keyword chips: type and press Enter (or a comma) to add, remove on the chip; pasted lists split (forms.js tagInput). */
function Tags({ value, onChange, label }: TagsProps) {
  const [draft, setDraft] = useState("");
  const add = (raw: string) => {
    const next = [...value];
    for (const tag of raw.split(/[,\n]/).map((part) => part.trim()).filter(Boolean)) {
      if (!next.includes(tag)) next.push(tag);
    }
    onChange(next);
    setDraft("");
  };
  const onKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if ((event.key === "Enter" || event.key === ",") && draft.trim()) {
      event.preventDefault();
      add(draft);
    } else if (event.key === "Backspace" && !draft && value.length) {
      onChange(value.slice(0, -1));
    }
  };
  const onPaste = (event: ClipboardEvent<HTMLInputElement>) => {
    const pasted = event.clipboardData.getData("text");
    if (/[,\n]/.test(pasted)) {
      event.preventDefault();
      add(draft + pasted);
    }
  };

  return (
    <div className="jobhunt-tags">
      {value.length > 0 && (
        <div className="jobhunt-tags__chips" role="list" aria-label={label}>
          {value.map((tag, index) => (
            <Chip
              key={tag}
              role="listitem"
              onRemove={() => {
                onChange(value.filter((_, at) => at !== index));
              }}
            >
              {tag}
            </Chip>
          ))}
        </div>
      )}
      <Textbox
        value={draft}
        onValueChange={setDraft}
        onKeyDown={onKeyDown}
        onPaste={onPaste}
        onBlur={() => {
          if (draft.trim()) add(draft);
        }}
        placeholder="Type and press Enter"
        autoComplete="off"
      />
    </div>
  );
}

export interface ProfileFormProps {
  readonly nodes: readonly FormNode[];
  /** The object schema of `value`, which picks each field's control and a new list item's values. */
  readonly schema: Schema;
  readonly value: FormObject;
  readonly onChange: (next: FormObject) => void;
  /** Errors by dotted path, e.g. "contact.firstName". */
  readonly errors?: Readonly<Record<string, string>>;
}

/** A schema-driven form (forms.js buildForm): `nodes` say what is shown, `schema` how each field is edited. */
export function ProfileForm({ nodes, schema, value, onChange, errors = {} }: ProfileFormProps) {
  return <Nodes nodes={nodes} shape={shapeOf(schema)} value={value} onChange={onChange} path="" errors={errors} />;
}
