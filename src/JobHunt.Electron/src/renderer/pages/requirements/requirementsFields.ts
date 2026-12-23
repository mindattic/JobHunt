import type { ListOption } from "@mindattic/electron-react";
import type { FormNode } from "../applicant/profileSections";

const choices = (...pairs: readonly (readonly [value: string, label: string])[]): readonly ListOption[] =>
  pairs.map(([value, label]) => ({ value, label }));

const WORKPLACES = choices(["remote", "Remote"], ["hybrid", "Hybrid"], ["onSite", "On-site"]);
const TYPES = choices(
  ["fullTime", "Full-time"],
  ["contract", "Contract"],
  ["contractToHire", "Contract-to-hire"],
  ["partTime", "Part-time"],
  ["temporary", "Temporary"],
  ["internship", "Internship"],
);
const LEVELS = choices(
  ["internship", "Internship"],
  ["entry", "Entry level"],
  ["associate", "Associate"],
  ["midSenior", "Mid-Senior"],
  ["director", "Director"],
  ["executive", "Executive"],
);
const POSTED = choices(["pastDay", "24 hours"], ["pastWeek", "Past week"], ["pastMonth", "Past month"], ["any", "Any time"]);
const SORT = choices(["mostRecent", "Most recent"], ["mostRelevant", "Most relevant"]);

const weight = (key: string, label: string): FormNode => ({ key, label, min: 0, step: 1, precision: 2 });

/** The Job Requirements form (requirements.js SCHEMA): what to search for and what to filter out. */
export const REQUIREMENTS: readonly FormNode[] = [
  { key: "name", label: "Name for this search", wide: true },
  {
    key: "searchTerms",
    label: "Search keywords & job titles",
    help: 'Each one is its own LinkedIn search, e.g. ".NET Developer", "Full Stack Engineer". Results are merged and de-duplicated.',
  },
  {
    group: "Where and how",
    key: "filters",
    fields: [
      { key: "workplaces", label: "Workplace (first checked is preferred)", kind: "multi", options: WORKPLACES },
      { key: "employmentTypes", label: "Employment types I will take", kind: "multi", options: TYPES },
      { key: "preferredEmploymentTypes", label: "Scored higher", kind: "multi", options: TYPES },
      { key: "location", label: "Location" },
      { key: "distanceMiles", label: "Within (miles)", min: 0 },
      { key: "minContractMonths", label: "Shortest contract (months)", min: 0 },
      { key: "experienceLevels", label: "Experience levels (none = any)", kind: "multi", options: LEVELS },
    ],
  },
  {
    group: "Pay",
    key: "filters",
    fields: [
      { key: "minAnnualSalary", label: "Minimum salary (yearly)", min: 0, step: 1000 },
      { key: "minHourlyRate", label: "Minimum hourly rate", min: 0, step: 1, precision: 2 },
      {
        key: "excludeUnknownSalary",
        label: "Skip jobs that don't state pay",
        help: "Off: they are kept, flagged, and get half salary credit.",
      },
    ],
  },
  {
    group: "Posting",
    key: "filters",
    fields: [
      { key: "datePosted", label: "Posted within", options: POSTED },
      { key: "quickApplyOnly", label: "Easy Apply jobs only" },
      { key: "underTenApplicants", label: "Under 10 applicants" },
      { key: "maxApplicants", label: "Skip jobs with more applicants than", min: 0 },
      { key: "sort", label: "Sort LinkedIn results by", options: SORT },
      { key: "maxPagesPerTerm", label: "Result pages per keyword", min: 1, max: 20 },
    ],
  },
  {
    group: "Rule out",
    key: "filters",
    fields: [
      { key: "companyBlocklist", label: "Never these companies" },
      { key: "mustHaveAnyTech", label: "Must use at least one of" },
      { key: "mustAvoidTech", label: "Must not use" },
      { key: "excludeStaffingAgencies", label: "Skip staffing agencies" },
    ],
  },
  {
    group: "Best-fit list",
    fields: [
      { key: "scoreThreshold", label: "Show jobs scoring at least", min: 0, max: 100 },
      {
        key: "maxDocumentsPerHunt",
        label: "Write résumés for the top",
        min: 1,
        max: 200,
        help: "Caps how many jobs per search get tailored documents (LLM cost).",
      },
    ],
  },
  {
    group: "How the score is weighted",
    key: "weights",
    help: "Relative weights; they are normalized to 100.",
    fields: [
      weight("requiredSkills", "Required skills"),
      weight("niceToHaveSkills", "Nice-to-have skills"),
      weight("titleAlignment", "Title match"),
      weight("salary", "Salary"),
      weight("workplace", "Workplace"),
      weight("employmentType", "Employment type"),
      weight("freshness", "Freshness"),
    ],
  },
];
