<?php
if ( ! defined( 'ABSPATH' ) ) {
	exit;
}

/**
 * Turns API responses into the HTML markup shared by both shortcodes and
 * both blocks. Every embed gets the same shape:
 *
 *   <div id="centaur-scores-{n}" class="centaur-scores-embed {custom class}">
 *     <style>@scope (#centaur-scores-{n}) { ...custom CSS... }</style>
 *     <div class="centaur-scores centaur-scores-columns-{1,2,3}">
 *       <div class="centaur-scores-group">
 *         <h3>Category name</h3>
 *         <div class="centaur-scores-scroll">
 *           <table class="centaur-scores-table">
 *             <thead>...</thead>
 *             <tbody><tr class="centaur-scores-row">...</tr>...</tbody>
 *           </table>
 *         </div>
 *       </div>
 *       ...
 *     </div>
 *     <p class="centaur-scores-legend">...</p> (competitions only)
 *   </div>
 */
class CS_Render {

	private static int $instance_counter = 0;

	public static function match( array $attrs ): string {
		$tenant_id = self::resolve_tenant( $attrs['tenant'] ?? '' );
		$match_id  = trim( (string) ( $attrs['match'] ?? '' ) );
		$scope     = trim( (string) ( $attrs['scope'] ?? '' ) );

		if ( '' === $tenant_id || '' === $match_id || '' === $scope ) {
			return self::error_markup( __( 'This Centaur Scores match result block is missing a tenant, match, or scope.', 'centaur-scores' ) );
		}

		$cache_key = 'match_' . md5( $tenant_id . '|' . $match_id . '|' . $scope );
		$client    = CS_Api_Client::from_settings();
		$result    = CS_Cache::get_or_fetch(
			$cache_key,
			CENTAUR_SCORES_MATCH_CACHE_TTL,
			function () use ( $client, $tenant_id, $match_id, $scope ) {
				return $client->get_live_scoring( $tenant_id, $match_id, $scope );
			}
		);

		if ( is_wp_error( $result ) ) {
			return self::error_markup( $result->get_error_message() );
		}

		$page   = $result['data'];
		$blocks = (array) ( $page['blocks'] ?? array() );

		// The live scope decides whether averages are included; leave the column out when it does not.
		$has_average = self::any_entry_has( $blocks, 'average' );

		$groups = array();
		foreach ( $blocks as $block ) {
			$entries = (array) ( $block['entries'] ?? array() );
			if ( empty( $entries ) ) {
				continue;
			}
			$groups[] = self::group_markup( (string) ( $block['name'] ?? '' ), self::match_table( $entries, $has_average ) );
		}

		return self::wrap( $attrs, implode( '', $groups ), $result['stale'] );
	}

	public static function competition( array $attrs ): string {
		$tenant_id      = self::resolve_tenant( $attrs['tenant'] ?? '' );
		$competition_id = trim( (string) ( $attrs['competition'] ?? '' ) );

		if ( '' === $tenant_id || '' === $competition_id ) {
			return self::error_markup( __( 'This Centaur Scores competition result block is missing a tenant or competition.', 'centaur-scores' ) );
		}

		$cache_key = 'competition_' . md5( $tenant_id . '|' . $competition_id );
		$client    = CS_Api_Client::from_settings();
		$result    = CS_Cache::get_or_fetch(
			$cache_key,
			CENTAUR_SCORES_COMPETITION_CACHE_TTL,
			function () use ( $client, $tenant_id, $competition_id ) {
				return $client->get_competition_results( $tenant_id, $competition_id );
			}
		);

		if ( is_wp_error( $result ) ) {
			return self::error_markup( $result->get_error_message() );
		}

		$document = $result['data'];
		$all      = (array) ( $document['groups'] ?? array() );
		$lines    = self::score_lines( $document );
		$columns  = array(
			// Both are missing from responses of an API older than this plugin version.
			'federation' => self::any_entry_has( $all, 'federationNumber' ),
			'average'    => self::any_entry_has( $all, 'average' ),
		);

		$groups = array();
		foreach ( $all as $group ) {
			$entries = (array) ( $group['entries'] ?? array() );
			if ( empty( $entries ) ) {
				continue;
			}
			$groups[] = self::group_markup( (string) ( $group['name'] ?? '' ), self::competition_table( $entries, $lines, $columns ) );
		}

		$legend = '';
		if ( ! empty( $groups ) ) {
			$legend = __( 'Struck-through scores do not count towards the total; - means the archer did not take part.', 'centaur-scores' );
			if ( self::uses_f1( $lines ) ) {
				$legend .= ' ' . __( 'F1 points per match and in total are shown in brackets.', 'centaur-scores' );
			}
		}

		return self::wrap( $attrs, implode( '', $groups ), $result['stale'], $legend );
	}

	/**
	 * Whether any entry of any group/block has a value for $key.
	 */
	private static function any_entry_has( array $groups, string $key ): bool {
		foreach ( $groups as $group ) {
			foreach ( (array) ( $group['entries'] ?? array() ) as $entry ) {
				if ( isset( $entry[ $key ] ) && '' !== $entry[ $key ] ) {
					return true;
				}
			}
		}
		return false;
	}

	/**
	 * The lines of match scores every archer gets. With several scoring rules
	 * each rule has its own line with only the rounds it covers; rounds no rule
	 * covers follow on a last, unlabelled line. With a single rule all rounds
	 * share one unlabelled line. Mirrors scoreLines() in the web UI
	 * (src/lib/publishedResults.ts).
	 *
	 * 'rule' is the index of the rule in each entry's 'rules', or null.
	 *
	 * @return array<int, array{label: string, rule: int|null, f1: bool, rounds: array}>
	 */
	private static function score_lines( array $document ): array {
		$rounds = (array) ( $document['rounds'] ?? array() );

		// Every entry lists the same rules covering the same rounds, so the first one describes them all.
		$rules = array();
		foreach ( (array) ( $document['groups'] ?? array() ) as $group ) {
			if ( ! empty( $group['entries'] ) ) {
				$first = reset( $group['entries'] );
				$rules = array_values( (array) ( $first['rules'] ?? array() ) );
				break;
			}
		}

		if ( count( $rules ) < 2 ) {
			return array(
				array(
					'label'  => '',
					'rule'   => empty( $rules ) ? null : 0,
					'f1'     => ! empty( $rules ) && 'f1' === ( $rules[0]['aggregation'] ?? '' ),
					'rounds' => $rounds,
				),
			);
		}

		$lines   = array();
		$covered = array();
		foreach ( $rules as $index => $rule ) {
			$ids         = array_column( (array) ( $rule['rounds'] ?? array() ), 'roundId' );
			$covered     = array_merge( $covered, $ids );
			$rule_rounds = self::rounds_matching( $rounds, $ids, true );
			if ( ! empty( $rule_rounds ) ) {
				$lines[] = array(
					'label'  => (string) ( $rule['name'] ?? '' ),
					'rule'   => $index,
					'f1'     => 'f1' === ( $rule['aggregation'] ?? '' ),
					'rounds' => $rule_rounds,
				);
			}
		}

		$uncovered = self::rounds_matching( $rounds, $covered, false );
		if ( ! empty( $uncovered ) ) {
			$lines[] = array(
				'label'  => '',
				'rule'   => null,
				'f1'     => false,
				'rounds' => $uncovered,
			);
		}
		return $lines;
	}

	/**
	 * The rounds whose id is ($included) or is not (! $included) in $ids, in round order.
	 */
	private static function rounds_matching( array $rounds, array $ids, bool $included ): array {
		return array_values(
			array_filter(
				$rounds,
				function ( $round ) use ( $ids, $included ) {
					return in_array( $round['id'] ?? '', $ids, true ) === $included;
				}
			)
		);
	}

	private static function uses_f1( array $lines ): bool {
		return in_array( true, array_column( $lines, 'f1' ), true );
	}

	/**
	 * Same columns as the public match results page of the web UI, except that
	 * the lines under the name are the ones configured for the live scope.
	 */
	private static function match_table( array $entries, bool $has_average ): string {
		$html  = '<table class="centaur-scores-table"><thead><tr>';
		$html .= '<th class="centaur-scores-position">#</th>';
		$html .= '<th class="centaur-scores-lines">' . esc_html__( 'Name', 'centaur-scores' ) . '</th>';
		$html .= '<th class="centaur-scores-arrows">' . esc_html__( 'Arrows', 'centaur-scores' ) . '</th>';
		if ( $has_average ) {
			$html .= '<th class="centaur-scores-average">' . esc_html__( 'Avg/arrow', 'centaur-scores' ) . '</th>';
		}
		$html .= '<th class="centaur-scores-score">' . esc_html__( 'Score', 'centaur-scores' ) . '</th>';
		$html .= '</tr></thead><tbody>';

		foreach ( $entries as $entry ) {
			$name = (string) ( $entry['line1'] ?? '' );
			if ( ! empty( $entry['aboveTarget'] ) ) {
				$name = '★ ' . $name;
			}
			$line2 = (string) ( $entry['line2'] ?? '' );

			$html .= '<tr class="centaur-scores-row">';
			$html .= '<td class="centaur-scores-position">' . esc_html( self::position_text( $entry ) ) . '</td>';
			$html .= '<td class="centaur-scores-lines"><strong>' . esc_html( $name ) . '</strong>';
			if ( '' !== $line2 ) {
				$html .= '<small>' . esc_html( $line2 ) . '</small>';
			}
			$html .= '</td>';
			$html .= '<td class="centaur-scores-arrows">' . esc_html( (string) ( $entry['arrows'] ?? '' ) ) . '</td>';
			if ( $has_average ) {
				$html .= '<td class="centaur-scores-average">' . esc_html( self::average_text( $entry ) ) . '</td>';
			}
			$html .= '<td class="centaur-scores-score">' . esc_html( (string) ( $entry['score'] ?? '' ) ) . '</td>';
			$html .= '</tr>';
		}

		return $html . '</tbody></table>';
	}

	/**
	 * Same table as the public competition results page of the web UI. The
	 * federation number and average have a column of their own when there is
	 * room, and fold under the name when there is not (see frontend.css).
	 */
	private static function competition_table( array $entries, array $lines, array $columns ): string {
		$uses_f1 = self::uses_f1( $lines );
		$tracks  = max( array_map( 'count', array_column( $lines, 'rounds' ) ) );
		// How much room the scores need decides at which width the table folds and stacks.
		$room = $tracks * ( $uses_f1 ? 2 : 1 );
		$size = $room <= 8 ? 'small' : ( $room <= 14 ? 'medium' : 'large' );

		$html  = '<table class="centaur-scores-table centaur-scores-competition centaur-scores-size-' . $size . ( $uses_f1 ? ' centaur-scores-f1' : '' ) . '" style="--cs-rounds:' . (int) $tracks . '">';
		$html .= '<thead><tr><th class="centaur-scores-position">#</th>';
		if ( $columns['federation'] ) {
			$html .= '<th class="centaur-scores-federation">' . esc_html__( 'Fed. no.', 'centaur-scores' ) . '</th>';
		}
		$html .= '<th class="centaur-scores-lines">' . esc_html__( 'Name', 'centaur-scores' ) . '</th>';
		if ( $columns['average'] ) {
			$html .= '<th class="centaur-scores-average">' . esc_html__( 'Avg/arrow', 'centaur-scores' ) . '</th>';
		}
		$html .= '<th class="centaur-scores-rounds"><span class="centaur-scores-rounds-title">' . esc_html__( 'Match scores', 'centaur-scores' ) . '</span>';
		foreach ( $lines as $line ) {
			$html .= '<span class="centaur-scores-line">' . self::line_label( $line ) . '<span class="centaur-scores-grid">';
			foreach ( $line['rounds'] as $round ) {
				$html .= self::round_name( $round );
			}
			$html .= '</span></span>';
		}
		$html .= '</th>';
		$html .= '<th class="centaur-scores-score">' . ( $uses_f1 ? esc_html__( 'Total (F1 points)', 'centaur-scores' ) : esc_html__( 'Total', 'centaur-scores' ) ) . '</th>';
		$html .= '</tr></thead><tbody>';

		foreach ( $entries as $entry ) {
			$federation = (string) ( $entry['federationNumber'] ?? '' );

			$html .= '<tr class="centaur-scores-row">';
			$html .= '<td class="centaur-scores-position">' . esc_html( self::position_text( $entry ) ) . '</td>';
			if ( $columns['federation'] ) {
				$html .= '<td class="centaur-scores-federation">' . esc_html( $federation ) . '</td>';
			}
			$html .= '<td class="centaur-scores-lines"><strong>' . esc_html( (string) ( $entry['name'] ?? '' ) ) . '</strong>';
			if ( '' !== $federation ) {
				$html .= '<small class="centaur-scores-folded">' . esc_html( $federation ) . '</small>';
			}
			if ( $columns['average'] ) {
				$html .= '<small class="centaur-scores-folded">' . esc_html( __( 'Avg/arrow', 'centaur-scores' ) . ' ' . self::average_text( $entry ) ) . '</small>';
			}
			$html .= '</td>';
			if ( $columns['average'] ) {
				$html .= '<td class="centaur-scores-average">' . esc_html( self::average_text( $entry ) ) . '</td>';
			}
			$html .= '<td class="centaur-scores-rounds">';
			foreach ( $lines as $line ) {
				$html .= '<span class="centaur-scores-line">' . self::line_label( $line ) . '<span class="centaur-scores-grid">';
				foreach ( $line['rounds'] as $round ) {
					$html .= self::round_score( $entry, $line, $round );
				}
				$html .= '</span></span>';
			}
			$html .= '</td>';
			$html .= '<td class="centaur-scores-score">' . esc_html( self::total_text( $entry, $uses_f1 ) ) . '</td>';
			$html .= '</tr>';
		}

		return $html . '</tbody></table>';
	}

	private static function line_label( array $line ): string {
		return '' === $line['label'] ? '' : '<span class="centaur-scores-line-label">' . esc_html( $line['label'] ) . '</span>';
	}

	/**
	 * The inner <bdi> keeps the text in reading order: the CSS cuts long names
	 * at the front ("...de 12"), which needs a right-to-left container.
	 */
	private static function round_name( array $round ): string {
		return '<span class="centaur-scores-round-name" title="' . esc_attr( (string) ( $round['longName'] ?? '' ) ) . '"><bdi dir="ltr">' . esc_html( (string) ( $round['shortName'] ?? '' ) ) . '</bdi></span>';
	}

	/**
	 * One score as it applies to this line: "-" when not shot, struck through
	 * when the line's rule did not count it, f1 points in brackets for f1 rules.
	 */
	private static function round_score( array $entry, array $line, array $round ): string {
		$round_id = (string) ( $round['id'] ?? '' );
		$score    = $entry['roundScores'][ $round_id ]['value'] ?? null;
		if ( null === $score ) {
			return '<span class="centaur-scores-round centaur-scores-absent">' . self::round_name( $round ) . '<span>-</span></span>';
		}

		$text  = (string) $score;
		$rules = array_values( (array) ( $entry['rules'] ?? array() ) );
		if ( null === $line['rule'] ) {
			$counts = ! empty( $entry['roundScores'][ $round_id ]['used'] );
		} else {
			$counts = false;
			foreach ( (array) ( $rules[ $line['rule'] ]['rounds'] ?? array() ) as $rule_round ) {
				if ( ( $rule_round['roundId'] ?? '' ) !== $round_id ) {
					continue;
				}
				$counts = ! empty( $rule_round['used'] );
				if ( $line['f1'] && isset( $rule_round['value'] ) ) {
					$text .= ' (' . $rule_round['value'] . ')';
				}
			}
		}

		$tag = $counts ? 'span' : 's';
		return '<span class="centaur-scores-round">' . self::round_name( $round ) . '<' . $tag . '>' . esc_html( $text ) . '</' . $tag . '></span>';
	}

	/**
	 * The competition total; with f1 scoring the total of the counting match
	 * scores followed by the f1 points in brackets.
	 */
	private static function total_text( array $entry, bool $uses_f1 ): string {
		if ( ! $uses_f1 ) {
			return isset( $entry['total'] ) ? (string) $entry['total'] : '-';
		}

		$match_total = 0;
		foreach ( (array) ( $entry['roundScores'] ?? array() ) as $score ) {
			if ( ! empty( $score['used'] ) ) {
				$match_total += (int) ( $score['value'] ?? 0 );
			}
		}
		$points = 0;
		foreach ( (array) ( $entry['rules'] ?? array() ) as $rule ) {
			if ( 'f1' === ( $rule['aggregation'] ?? '' ) ) {
				$points += (int) ( $rule['total'] ?? 0 );
			}
		}
		return $match_total . ' (' . $points . ')';
	}

	private static function position_text( array $entry ): string {
		$position = (string) ( $entry['position'] ?? '' );
		return empty( $entry['needsTieBreaker'] ) ? $position : $position . '*';
	}

	private static function average_text( array $entry ): string {
		return isset( $entry['average'] ) ? number_format_i18n( (float) $entry['average'], 2 ) : '-';
	}

	private static function group_markup( string $name, string $table ): string {
		return '<div class="centaur-scores-group"><h3>' . esc_html( $name ) . '</h3><div class="centaur-scores-scroll">' . $table . '</div></div>';
	}

	/**
	 * Wraps rendered groups in the outer container, applying the custom class,
	 * the column count, and the custom-CSS <style> tag scoped with @scope so
	 * it cannot leak into the rest of the page.
	 */
	private static function wrap( array $attrs, string $inner, bool $stale, string $legend = '' ): string {
		self::$instance_counter++;
		$id = 'centaur-scores-' . self::$instance_counter;

		$columns = isset( $attrs['columns'] ) ? (int) $attrs['columns'] : 1;
		if ( $columns < 1 || $columns > 3 ) {
			$columns = 1;
		}

		$classes = array( 'centaur-scores-embed' );
		if ( ! empty( $attrs['class'] ) ) {
			foreach ( preg_split( '/\s+/', trim( (string) $attrs['class'] ) ) as $class ) {
				if ( '' !== $class ) {
					$classes[] = sanitize_html_class( $class );
				}
			}
		}
		if ( ! empty( $attrs['wrapper_classes'] ) && is_array( $attrs['wrapper_classes'] ) ) {
			$classes = array_merge( $classes, array_map( 'sanitize_html_class', $attrs['wrapper_classes'] ) );
		}

		$style_attr = ! empty( $attrs['wrapper_style'] ) ? ' style="' . esc_attr( $attrs['wrapper_style'] ) . '"' : '';

		wp_enqueue_style( 'centaur-scores-frontend' );

		$custom_css = CS_Settings::get_settings()['custom_css'];

		$html  = '<div id="' . esc_attr( $id ) . '" class="' . esc_attr( implode( ' ', $classes ) ) . '"' . $style_attr . '>';
		if ( '' !== trim( $custom_css ) ) {
			$html .= '<style>@scope (#' . esc_attr( $id ) . ') {' . $custom_css . '}</style>';
		}
		if ( $stale && current_user_can( 'manage_options' ) ) {
			$html .= '<p class="centaur-scores-notice">' . esc_html__( 'Showing the last successfully retrieved results; the Centaur Scores API could not be reached just now.', 'centaur-scores' ) . '</p>';
		}
		if ( '' === $inner ) {
			$html .= '<p class="centaur-scores-empty">' . esc_html__( 'No results are available yet.', 'centaur-scores' ) . '</p>';
		} else {
			$html .= '<div class="centaur-scores centaur-scores-columns-' . esc_attr( (string) $columns ) . '">' . $inner . '</div>';
			if ( '' !== $legend ) {
				$html .= '<p class="centaur-scores-legend">' . esc_html( $legend ) . '</p>';
			}
		}
		$html .= '</div>';

		return $html;
	}

	/**
	 * Visitors without manage_options only ever see a generic message - the
	 * underlying error text can mention API URLs, HTTP codes, etc, and is
	 * only useful for whoever can act on it from the settings page.
	 */
	private static function error_markup( string $message ): string {
		if ( ! current_user_can( 'manage_options' ) ) {
			return '<p class="centaur-scores-error">' . esc_html__( 'Results are currently unavailable.', 'centaur-scores' ) . '</p>';
		}
		return '<p class="centaur-scores-error">' . esc_html( sprintf( /* translators: %s: error detail */ __( 'Centaur Scores: %s', 'centaur-scores' ), $message ) ) . '</p>';
	}

	private static function resolve_tenant( string $tenant ): string {
		$tenant = trim( $tenant );
		if ( '' !== $tenant ) {
			return $tenant;
		}
		return trim( (string) CS_Settings::get_settings()['tenant_id'] );
	}
}
