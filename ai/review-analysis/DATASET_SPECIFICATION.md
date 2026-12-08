# Review Aspect Dataset Specification

## Scope

This specification defines the local research dataset for aspect-based sentiment
analysis (ABSA) of English customer service reviews. It does not define a model,
API, database migration, or production analysis workflow.

The required aspects are:

- `Workmanship`
- `Punctuality`
- `Communication`
- `PriceTransparency`

Each aspect receives one label:

- `Positive`
- `Negative`
- `Neutral`
- `NotMentioned`

## JSONL format

The dataset is stored as UTF-8 JSON Lines (`.jsonl`). Each line is one complete
JSON object and represents exactly one review.

```json
{
  "reviewId": "genuine-review-0001",
  "text": "The repair was excellent, but the provider arrived late.",
  "sourceType": "genuine_application",
  "split": "train",
  "aspects": {
    "Workmanship": {
      "label": "Positive",
      "evidenceText": "The repair was excellent"
    },
    "Punctuality": {
      "label": "Negative",
      "evidenceText": "the provider arrived late"
    },
    "Communication": {
      "label": "NotMentioned",
      "evidenceText": null
    },
    "PriceTransparency": {
      "label": "NotMentioned",
      "evidenceText": null
    }
  }
}
```

Required field rules:

| Field | Rule |
|---|---|
| `reviewId` | Unique, stable string. Never reuse an ID across train, validation or test |
| `text` | Exact review text used for annotation and model input |
| `sourceType` | `genuine_application` or `synthetic_research` |
| `split` | `train`, `validation`, `test`, or `illustrative` for documentation-only examples |
| `aspects` | Exactly the four required aspect names |
| `label` | One of `Positive`, `Negative`, `Neutral`, `NotMentioned` |
| `evidenceText` | An exact or minimal contiguous excerpt from `text` for a mentioned aspect; `null` for `NotMentioned` |

For a mentioned aspect, evidence should be concise and sufficient to explain
the label. It may contain more than one sentence when one short excerpt is not
enough. Do not copy text from outside the review.

See `examples.jsonl` for illustrative synthetic records. All eight records use
`split: "illustrative"` and must not be treated as actual training, validation
or test data. Their distribution must not be interpreted as a 60/20/20
evaluation split, and they are not genuine customer reviews.

## Annotation rules

### Positive

Use `Positive` when the review explicitly expresses satisfaction, praise,
reliability, fairness or a favourable outcome for that aspect.

Examples:

- Workmanship: "The repair was excellent."
- Punctuality: "They arrived right on time."
- Communication: "The provider explained every step clearly."
- PriceTransparency: "The final charge matched the estimate."

### Negative

Use `Negative` when the review explicitly expresses dissatisfaction, failure,
delay, uncertainty or unfairness for that aspect.

Examples:

- Workmanship: "The tap started leaking again the next day."
- Punctuality: "The technician arrived two hours late."
- Communication: "My messages were ignored."
- PriceTransparency: "The final bill included unexpected charges."

### Neutral

Use `Neutral` only when the aspect is discussed, but the text does not express a
clear positive or negative judgement. Factual reporting can be neutral.

Examples:

- "The provider arrived at 10:00."
- "The estimate was 400 rupees and the final bill was 400 rupees."
- "We exchanged two messages before the visit."

Do not use `Neutral` merely because the annotator is uncertain. Discuss uncertain
or ambiguous records during adjudication and preserve a final deterministic
label.

### NotMentioned

Use `NotMentioned` when the review provides no meaningful information about the
aspect. General praise such as "Great service" is not automatically assigned to
every aspect; an aspect needs evidence specific to that aspect.

`evidenceText` must be `null` for `NotMentioned`.

### Mixed opinions within one aspect

If the same aspect contains both positive and negative judgements:

1. Label the aspect `Neutral` only when the positive and negative evidence is
   sufficiently balanced that neither clearly dominates.
2. Label `Positive` or `Negative` when the review clearly says the final outcome
   was predominantly favourable or unfavourable.
3. Record the shortest evidence that contains the mixed opinion or the statement
   of the overall outcome.
4. Do not combine two reviews or evidence from unrelated reviews.

Examples:

- "The plumber arrived late, but did not miss the appointment window after
  calling ahead" should remain `Negative` for Punctuality if lateness is the
  stated outcome.
- "The work was good, although one small issue needed fixing" is `Neutral` when
  neither positive nor negative sentiment dominates.
- "The repair quality was good overall despite a small cosmetic scratch" may be
  `Positive` if the overall outcome is explicitly favourable.

### Aspect boundaries

- **Workmanship:** repair quality, installation quality, durability, cleanliness,
  correctness and completion of the physical service.
- **Punctuality:** arrival, start time, completion time, delays and adherence to
  appointments.
- **Communication:** clarity, responsiveness, explanations, updates and
  professionalism of messages/calls.
- **PriceTransparency:** estimates, quotations, final charges, hidden fees,
  pricing explanations and agreement between quoted and charged amounts.
- Customer-service politeness belongs under Communication only when the review
  contains evidence of communication or interaction, not automatically from
  "polite service".

### Annotation quality

- Annotate each aspect independently.
- Do not infer facts not present in the review.
- Preserve contradictory text instead of silently repairing it.
- If the review is too ambiguous after discussion, exclude it from the evaluation
  dataset and record the exclusion reason in research notes.
- A second annotator should review a sample or the full dataset where practical;
  report inter-annotator agreement for the labelled sample.

## Genuine and synthetic records

`genuine_application` records originate from real application reviews and must
follow the application's consent, privacy and research-governance requirements.

`synthetic_research` records are authored solely to illustrate or augment model
development. They must:

- Never be shown in the product as customer reviews.
- Never be included in a provider's rating or review count.
- Never be represented as genuine user feedback in reports or demonstrations.
- Be explicitly identified in datasets, experiment tables and publications.

Synthetic records may supplement development but must not replace a held-out
evaluation set of genuine reviews.

## Dataset split

For a sufficiently large dataset, target a **review-level** split rather than an
aspect-level split:

- 60% train
- 20% validation
- 20% held-out test

All four aspect annotations for a review remain together. The same review, near
duplicate or paraphrased duplicate must not appear in more than one split.

For a small dataset, do not force exact percentages when doing so would remove
an important aspect/class from validation or test. Prioritise grouping every
record for a review into one split and obtaining adequate coverage of all
aspects and labels. When complete class coverage is impossible, state the
missing labels and do not report misleading aggregate metrics for unsupported
comparisons.

Recommended procedure:

1. Remove exact and near-duplicate review texts before splitting.
2. Generate a normalized-text fingerprint for exact duplicate detection by
   lowercasing, normalizing whitespace and removing leading/trailing whitespace.
3. For suspected near duplicates, compute text similarity using a TF-IDF cosine
   score or an explicitly recorded embedding model and threshold. Manually review
   all candidates above the chosen threshold for paraphrase duplication.
4. Group records by `reviewId`; do not split its aspect records independently.
5. Use a fixed, recorded split seed, such as `42`, and record the duplicate
   procedure, seed and split counts with the experiment.
6. Stratify by source type and, where practical, by sentiment/aspect coverage.
7. Keep genuine application records in train, validation and test independently.
8. Keep synthetic research records out of the test set unless the separate
   research question explicitly evaluates synthetic data.
9. Keep the test set unchanged after implementation begins.
10. Use the validation set for thresholds, prompts and model choices.
11. With a small dataset, use grouped or review-level cross-validation only on
   the train/validation pool; retain the original held-out test set.

## Evaluation metrics

Report results separately for:

- Each aspect.
- Each of the four labels.
- The four-aspect aggregate.

Required metrics:

1. Per-aspect precision, recall and F1 for every label:
   `Positive`, `Negative`, `Neutral`, `NotMentioned`.
2. Macro F1:
   - Unweighted mean over all four labels within each aspect.
   - Overall macro F1 averaged across the four aspects.
3. Aspect-mention detection F1:
   - Convert `Positive`, `Negative` and `Neutral` to `Mentioned`.
   - Convert `NotMentioned` to `NotMentioned`.
   - Treat `Mentioned` as the positive class.
   - Report mention precision, recall and binary F1 per aspect and overall.
4. Sentiment-only macro F1:
   - Evaluate only aspect records whose gold label is `Positive`, `Negative` or
     `Neutral`.
   - Report the unweighted mean F1 for those three sentiment labels per aspect
     and overall, without allowing `NotMentioned` predictions to improve the
     result.
5. Exact-match accuracy for all four aspect labels in a review.
6. Confusion matrices per aspect.
7. Class-support counts for every reported label, aspect and split. Clearly mark
   metrics that are absent or unstable because a class has zero or very few
   examples.

Do not report only overall accuracy because `NotMentioned` may dominate the
dataset and hide weak performance on mentioned aspects.

