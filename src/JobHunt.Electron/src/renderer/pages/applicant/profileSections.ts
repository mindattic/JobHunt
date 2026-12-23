import type { ListOption } from "@mindattic/electron-react";

/** A value of the form: a profile or one of its sub-objects or list items. */
export type FormObject = Record<string, unknown>;

/**
 * How a field is edited. Left out, it comes from the field's schema: string text, integer or number a number, boolean
 * a check box, enum a select, string array tags. "multi" is an array picked from `options` with check boxes.
 */
export type FieldKind = "text" | "textarea" | "number" | "bool" | "select" | "tags" | "multi" | "month" | "email" | "tel" | "url";

export interface FieldNode {
  readonly key: string;
  readonly label: string;
  readonly kind?: FieldKind;
  readonly options?: readonly ListOption[];
  readonly help?: string;
  readonly placeholder?: string;
  readonly rows?: number;
  readonly min?: number;
  readonly max?: number;
  readonly step?: number;
  /** Decimal places kept; left out, as many as `step` has. */
  readonly precision?: number;
  readonly wide?: boolean;
  readonly autoComplete?: string;
}

/** Fields of a sub-object (`key`) or of the object itself, under a heading. */
export interface GroupNode {
  readonly group: string;
  readonly key?: string;
  readonly help?: string;
  readonly fields: readonly FormNode[];
}

/** An editable, reorderable list; each item is a card of `fields`. */
export interface ListNode {
  readonly list: string;
  readonly key: string;
  readonly item: string;
  readonly help?: string;
  readonly title: (item: FormObject) => string;
  /** Values a new item starts with beyond its schema's defaults. */
  readonly make?: () => FormObject;
  readonly fields: readonly FormNode[];
}

export type FormNode = FieldNode | GroupNode | ListNode;

export interface FormSection {
  readonly id: string;
  readonly title: string;
  readonly nodes: readonly FormNode[];
}

const choices = (values: readonly string[]): readonly ListOption[] =>
  values.map((value) => ({ value, label: value || "—" }));

const text = (value: unknown): string => (typeof value === "string" ? value : "");
const join = (separator: string, ...parts: unknown[]): string => parts.map(text).filter(Boolean).join(separator);

const EMPLOYMENT = choices(["", "Full-time", "Part-time", "Contract", "Contract-to-hire", "Temporary", "Internship", "Freelance", "Self-employed"]);
const LEVELS = choices(["", "Beginner", "Intermediate", "Advanced", "Expert"]);
const PROFICIENCY = choices(["", "Elementary", "Limited working", "Professional working", "Full professional", "Native or bilingual"]);
const EDUCATION = choices(["", "High school", "Associate", "Bachelor's", "Master's", "Doctorate", "Professional"]);

export const DECLINE = "I don't wish to answer";

/** The Applicant tab's sections, in order (applicant.js SECTIONS); board sign-in is BoardSignIns, after Address. */
export const SECTIONS: readonly FormSection[] = [
  {
    id: "contact",
    title: "Name & contact",
    nodes: [
      {
        group: "Name",
        key: "contact",
        fields: [
          { key: "firstName", label: "First name", autoComplete: "given-name" },
          { key: "middleName", label: "Middle name" },
          { key: "lastName", label: "Last name", autoComplete: "family-name" },
          { key: "suffix", label: "Suffix" },
          { key: "preferredName", label: "Preferred name" },
          { key: "pronouns", label: "Pronouns" },
        ],
      },
      {
        group: "Contact",
        key: "contact",
        fields: [
          { key: "email", label: "Email", kind: "email" },
          { key: "secondaryEmail", label: "Secondary email", kind: "email" },
          { key: "phoneCountryCode", label: "Country code" },
          { key: "phone", label: "Phone", kind: "tel" },
          { key: "phoneType", label: "Phone type", kind: "select", options: choices(["Mobile", "Home", "Work"]) },
          { key: "secondaryPhone", label: "Secondary phone", kind: "tel" },
        ],
      },
    ],
  },
  {
    id: "address",
    title: "Address",
    nodes: [
      {
        group: "Address",
        key: "contact",
        fields: [
          {
            group: "Mailing address",
            key: "address",
            fields: [
              { key: "street1", label: "Street", autoComplete: "address-line1", wide: true },
              { key: "street2", label: "Apt / suite", autoComplete: "address-line2" },
              { key: "city", label: "City" },
              { key: "state", label: "State / province" },
              { key: "postalCode", label: "ZIP / postal code" },
              { key: "county", label: "County" },
              { key: "country", label: "Country" },
            ],
          },
        ],
      },
    ],
  },
  {
    id: "summary",
    title: "Professional summary",
    nodes: [
      {
        group: "Summary",
        key: "summary",
        fields: [
          { key: "headline", label: "Headline", wide: true, help: 'One line, e.g. "Senior .NET engineer, 12 years in healthcare billing"' },
          { key: "summary", label: "Summary", kind: "textarea", rows: 5 },
          { key: "totalYearsExperience", label: "Total years of experience", min: 0 },
          { key: "highestEducation", label: "Highest education", kind: "select", options: EDUCATION },
        ],
      },
    ],
  },
  {
    id: "experience",
    title: "Work history",
    nodes: [
      {
        list: "Work history",
        key: "experience",
        item: "Job",
        help: "Most recent first. Bullets are the facts your tailored résumés are built from — keep each one true and specific.",
        title: (x) => join(" at ", x.title, x.employer),
        make: () => ({ mayContact: true }),
        fields: [
          { key: "title", label: "Job title" },
          { key: "employer", label: "Employer" },
          { key: "location", label: "Location" },
          { key: "wasRemote", label: "Remote role" },
          { key: "startDate", label: "Start", kind: "month" },
          { key: "endDate", label: "End (blank = current)", kind: "month" },
          { key: "employmentType", label: "Employment type", kind: "select", options: EMPLOYMENT },
          { key: "industry", label: "Industry" },
          { key: "summary", label: "What the role was", kind: "textarea", rows: 3 },
          { key: "technologies", label: "Technologies used" },
          {
            list: "Accomplishments",
            key: "bullets",
            item: "Bullet",
            title: (b) => text(b.text).slice(0, 70),
            fields: [
              { key: "text", label: "Accomplishment", kind: "textarea", rows: 2, help: "Action verb + what you did + the result. Only real numbers." },
              { key: "keywords", label: "Keywords this shows" },
            ],
          },
          { key: "reasonForLeaving", label: "Reason for leaving" },
          { key: "finalAnnualSalary", label: "Final annual salary", min: 0 },
          { key: "supervisorName", label: "Supervisor name" },
          { key: "supervisorTitle", label: "Supervisor title" },
          { key: "supervisorPhone", label: "Supervisor phone", kind: "tel" },
          { key: "supervisorEmail", label: "Supervisor email", kind: "email" },
          { key: "mayContact", label: "May contact this employer" },
        ],
      },
    ],
  },
  {
    id: "education",
    title: "Education",
    nodes: [
      {
        list: "Education",
        key: "education",
        item: "School",
        title: (x) => join(", ", x.degree, x.fieldOfStudy, x.school),
        make: () => ({ graduated: true }),
        fields: [
          { key: "school", label: "School" },
          { key: "degree", label: "Degree" },
          { key: "fieldOfStudy", label: "Field of study" },
          { key: "minor", label: "Minor" },
          { key: "location", label: "Location" },
          { key: "graduated", label: "Graduated" },
          { key: "startDate", label: "Start", kind: "month" },
          { key: "endDate", label: "End", kind: "month" },
          { key: "gpa", label: "GPA" },
          { key: "honors", label: "Honors" },
          { key: "activities", label: "Activities", kind: "textarea", rows: 2 },
          { key: "coursework", label: "Relevant coursework" },
        ],
      },
    ],
  },
  {
    id: "skills",
    title: "Skills",
    nodes: [
      {
        list: "Skills",
        key: "skills",
        item: "Skill",
        help: "Hard skills (languages, frameworks), soft skills (mentoring), tools, and business domains.",
        title: (x) => (text(x.name) ? `${text(x.name)} (${text(x.kind) || "hard"})` : ""),
        fields: [
          { key: "name", label: "Skill" },
          { key: "kind", label: "Kind" },
          { key: "years", label: "Years", min: 0, step: 0.5 },
          { key: "level", label: "Level", kind: "select", options: LEVELS },
          { key: "lastUsed", label: "Last used (year)" },
          { key: "featured", label: "Always feature on my résumé" },
          { key: "aliases", label: "Also known as", help: 'Other names postings use, e.g. "dotnet", "ASP.NET Core"' },
        ],
      },
    ],
  },
  {
    id: "certifications",
    title: "Certifications & licenses",
    nodes: [
      {
        list: "Certifications",
        key: "certifications",
        item: "Certification",
        title: (x) => text(x.name),
        fields: [
          { key: "name", label: "Name" },
          { key: "issuer", label: "Issuer" },
          { key: "issuedDate", label: "Issued", kind: "month" },
          { key: "expiresDate", label: "Expires", kind: "month" },
          { key: "credentialId", label: "Credential ID" },
          { key: "credentialUrl", label: "Credential URL", kind: "url" },
        ],
      },
    ],
  },
  {
    id: "projects",
    title: "Projects",
    nodes: [
      {
        list: "Projects",
        key: "projects",
        item: "Project",
        title: (x) => text(x.name),
        fields: [
          { key: "name", label: "Name" },
          { key: "role", label: "Your role" },
          { key: "url", label: "URL", kind: "url" },
          { key: "startDate", label: "Start", kind: "month" },
          { key: "endDate", label: "End", kind: "month" },
          { key: "description", label: "Description", kind: "textarea", rows: 3 },
          { key: "technologies", label: "Technologies" },
        ],
      },
    ],
  },
  {
    id: "accomplishments",
    title: "Awards, publications, volunteering & more",
    nodes: [
      {
        list: "Accomplishments",
        key: "accomplishments",
        item: "Entry",
        title: (x) => (text(x.title) ? `${text(x.title)} (${text(x.kind)})` : ""),
        fields: [
          { key: "kind", label: "Kind" },
          { key: "title", label: "Title" },
          { key: "organization", label: "Organization" },
          { key: "date", label: "Date", kind: "month" },
          { key: "url", label: "URL", kind: "url" },
          { key: "description", label: "Description", kind: "textarea", rows: 2 },
        ],
      },
    ],
  },
  {
    id: "languages",
    title: "Languages",
    nodes: [
      {
        list: "Languages",
        key: "languages",
        item: "Language",
        title: (x) => text(x.language),
        fields: [
          { key: "language", label: "Language" },
          { key: "proficiency", label: "Proficiency", kind: "select", options: PROFICIENCY },
        ],
      },
    ],
  },
  {
    id: "references",
    title: "References",
    nodes: [
      {
        list: "References",
        key: "references",
        item: "Reference",
        title: (x) => text(x.name),
        fields: [
          { key: "name", label: "Name" },
          { key: "relationship", label: "Relationship" },
          { key: "company", label: "Company" },
          { key: "title", label: "Their title" },
          { key: "email", label: "Email", kind: "email" },
          { key: "phone", label: "Phone", kind: "tel" },
          { key: "yearsKnown", label: "Years known", min: 0 },
        ],
      },
    ],
  },
  {
    id: "links",
    title: "Links",
    nodes: [
      {
        list: "Links",
        key: "links",
        item: "Link",
        help: "GitHub, portfolio, personal site, Stack Overflow — anything you want applications to link to.",
        title: (x) => text(x.label),
        fields: [
          { key: "label", label: "Label" },
          { key: "url", label: "URL", kind: "url" },
        ],
      },
    ],
  },
  {
    id: "authorization",
    title: "Work authorization & background",
    nodes: [
      {
        group: "Authorization",
        key: "authorization",
        fields: [
          { key: "authorizedCountries", label: "Authorized to work in" },
          { key: "requiresSponsorship", label: "Will need visa sponsorship" },
          { key: "citizenship", label: "Citizenship" },
          { key: "visaStatus", label: "Visa status" },
          { key: "workPermitExpires", label: "Work permit expires", kind: "month" },
          { key: "securityClearance", label: "Security clearance" },
          { key: "clearanceActive", label: "Clearance is active" },
          { key: "isOver18", label: "I am 18 or older" },
          { key: "hasDriversLicense", label: "I have a driver's license" },
          { key: "hasReliableTransportation", label: "Reliable transportation" },
          { key: "consentsToBackgroundCheck", label: "Consent to a background check" },
          { key: "consentsToDrugTest", label: "Consent to a drug test" },
          { key: "hasNonCompete", label: "Bound by a non-compete" },
          { key: "nonCompeteDetails", label: "Non-compete details" },
          { key: "previouslyEmployedAtTarget", label: "Previously worked at companies I apply to" },
        ],
      },
    ],
  },
  {
    id: "compensation",
    title: "Compensation",
    nodes: [
      {
        group: "Pay",
        key: "compensation",
        fields: [
          { key: "currency", label: "Currency" },
          { key: "currentAnnualSalary", label: "Current salary (yearly)", min: 0 },
          { key: "desiredAnnualSalary", label: "Desired salary (yearly)", min: 0 },
          { key: "minimumAnnualSalary", label: "Minimum salary (yearly)", min: 0 },
          { key: "desiredHourlyRate", label: "Desired hourly rate", min: 0, step: 0.01 },
          { key: "minimumHourlyRate", label: "Minimum hourly rate", min: 0, step: 0.01 },
          { key: "openToEquity", label: "Open to equity" },
          { key: "notes", label: "Notes", kind: "textarea", rows: 2 },
        ],
      },
    ],
  },
  {
    id: "preferences",
    title: "What I want next",
    nodes: [
      {
        group: "Preferences",
        key: "preferences",
        help: "Your first job requirements are built from these.",
        fields: [
          { key: "desiredTitles", label: "Job titles I want" },
          { key: "wantsRemote", label: "Remote" },
          { key: "wantsHybrid", label: "Hybrid" },
          { key: "wantsOnSite", label: "On-site" },
          { key: "wantsFullTime", label: "Full-time" },
          { key: "wantsContract", label: "Contract" },
          { key: "wantsContractToHire", label: "Contract-to-hire" },
          { key: "wantsPartTime", label: "Part-time" },
          { key: "minimumContractMonths", label: "Shortest contract I will take (months)", min: 0 },
          { key: "willingToRelocate", label: "Willing to relocate" },
          { key: "relocationLocations", label: "Would relocate to" },
          { key: "maxTravelPercent", label: "Max travel (%)", min: 0, max: 100 },
          { key: "maxCommuteMiles", label: "Max commute (miles)", min: 0 },
          { key: "preferredTimeZones", label: "Time zones I can work in" },
          { key: "preferredIndustries", label: "Industries I prefer" },
          { key: "avoidIndustries", label: "Industries to avoid" },
          { key: "preferredCompanySizes", label: "Company sizes" },
          { key: "companyBlocklist", label: "Never apply to" },
          { key: "noticePeriodWeeks", label: "Notice period (weeks)", min: 0 },
          { key: "earliestStartDate", label: "Earliest start", placeholder: "e.g. 2 weeks after offer" },
          { key: "canWorkShifts", label: "Can work shifts" },
          { key: "canWorkWeekends", label: "Can work weekends" },
          { key: "canBeOnCall", label: "Can be on call" },
        ],
      },
    ],
  },
  {
    id: "keywords",
    title: "My keyword lists",
    nodes: [
      {
        list: "Keyword lists",
        key: "keywordLists",
        item: "List",
        help: "Any list you want kept: domains you know, methodologies, words recruiters should see.",
        title: (x) => text(x.name),
        fields: [
          { key: "name", label: "List name" },
          { key: "keywords", label: "Keywords" },
        ],
      },
    ],
  },
  {
    id: "textblocks",
    title: "My text blocks",
    nodes: [
      {
        list: "Text blocks",
        key: "textBlocks",
        item: "Block",
        help: "Reusable writing: an elevator pitch, a leadership story, why you are looking. Cover letters and open questions draw on these.",
        title: (x) => text(x.title),
        fields: [
          { key: "title", label: "Title" },
          { key: "body", label: "Text", kind: "textarea", rows: 5 },
        ],
      },
    ],
  },
  {
    id: "custom",
    title: "Anything else",
    nodes: [
      {
        list: "Custom fields",
        key: "customFields",
        item: "Field",
        help: "A label and a value for anything a form might ask that nothing above covers.",
        title: (x) => text(x.label),
        fields: [
          { key: "label", label: "Label" },
          { key: "value", label: "Value" },
        ],
      },
    ],
  },
  {
    id: "answers",
    title: "Saved screening answers",
    nodes: [
      {
        list: "Answers",
        key: "answers",
        item: "Answer",
        help: "Answers to questions applications ask. Only confirmed answers are used without asking you.",
        title: (x) => text(x.question),
        make: () => ({ updatedAt: new Date().toISOString() }),
        fields: [
          { key: "question", label: "Question", wide: true },
          { key: "answer", label: "Answer", kind: "textarea", rows: 2 },
          { key: "confirmed", label: "Confirmed" },
        ],
      },
    ],
  },
  {
    id: "disclosures",
    title: "Voluntary self-identification",
    nodes: [
      {
        group: "US EEO questions (optional)",
        key: "disclosures",
        help: "Everything defaults to \"I don't wish to answer\".",
        fields: [
          { key: "gender", label: "Gender" },
          { key: "raceEthnicity", label: "Race / ethnicity" },
          { key: "veteranStatus", label: "Veteran status" },
          { key: "disabilityStatus", label: "Disability status" },
          { key: "sexualOrientation", label: "Sexual orientation" },
        ],
      },
    ],
  },
];
